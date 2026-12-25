# Buildkit for s&box

## Context
Eight independent addons extend Facepunch Sandbox. Circuit, Blueprint, Stack and Align share building conventions. [Access](../access/README.md) provides Keys, the Lockpick, Hackpad and Camera Tablet. [Safeguard](../safeguard/README.md) provides host permissions and prop protection. [Sign](../sign/README.md) puts text screens in the world and [Surface](../surface/README.md) changes how a prop's material looks. Games can [exclude individual items and actions](GameItems.md). The table records references for the four building addons.

| Addon | Replaces (GMod) | Reference license | How we use it |
|---|---|---|---|
| **Circuit**, which includes the **Chip** scripting chip | wiremod/wire + Expression 2 | Apache-2.0 | Behaviour reference. **wiremod/wirebox** (MIT, s&box) is a code reference. Use the authored Circuit field models for placement and previews. |
| **Blueprint** | wiremod/advdupe2 | Apache-2.0 | Behaviour reference |
| **Stack** | Improved Stacker | No license file in the repo | **Clean room**: written from the feature list only, with no code read or copied |
| **Align** | ACF-Team/precision-alignment | MIT | Code and behaviour reference |

The family name is **Buildkit**. Our code is original and MIT-licensed, and `THIRD_PARTY_NOTICES.md` credits every reference.
> Stack: whoever wrote the code, the repo grants no license, so we can't copy it. Stacking is simple to build from the feature list, so we lose nothing.

## Standalone Safeguard

[Safeguard](../safeguard/README.md) owns the host permission API. Keep the Sandbox scripts independent of the four tools, Access and any roleplay UI. Consumers must check the current caller and the full target set at the time of each operation. Verify that Safeguard’s own scene hooks start the ledger and ghost view before the Play bridge runs. Register the optional host checks for Circuit, Blueprint, Stack and Align at scene startup. Test both the compiled policy and the mounted scripts. A solo test can exercise a grant table with a real recipient but cannot demonstrate two live player sessions.

### Prop physics

Safeguard owns standalone [prop physics](../safeguard/Physics.md) and temporary ghosting. Use one physics implementation per game. Keep it independent of the optional BuildGuard adapter and any roleplay project. Verify host-controlled ghost tags, matching player collision rules and presentation by default at 45% of the current renderer alpha. Clearing the tag must reveal the latest tint without changing saved paint. Test an ordinary prop, a tinted prop and a tagged hierarchy. Circuit Fading Doors separately use 55% of their original opacity when open.

## Sandbox integration references
| Question | Answer | Evidence |
|---|---|---|
| How does an addon plug into Sandbox? | Addon project with `"Type": "addon"` and `Metadata.ParentPackage: "facepunch.sandbox"`. Logic lives in **`.csx` scripts under `Assets/`**, because addons can't ship a `Code/` folder. Circuit lists gates and devices directly in its own tab. | Engine template `sbox/templates/sandbox.addon/` (`$ident.sbproj`, `Assets/entity/PetMelon.csx`) and `CircuitCatalogSheet.csx` |
| Can a script be a toolgun tool? | Yes. Subclass `ToolMode`. Tools are found by `TypeLibrary.GetTypes<ToolMode>()`. | Sandbox ships `Assets/tools/decals/DecalTool.csx`, `FingerPoser.csx`, `EyePoser.csx` |
| Does networking work in scripts? | Yes: `[Sync]`, `[Rpc.Host( NetFlags.OwnerOnly )]` and `[Rpc.Broadcast]` all work. | Used in `DecalTool.csx:80,267,307`, `FingerPoser.csx:477,967` |
| Host action pattern | Owner input → `[Rpc.Host(OwnerOnly)]` → `FireToolAction()` (cancellable) → `CanTarget()` (ownership) → act → `SetOwner`, `Track`, `AddUndoObject` → `FirePostToolAction()`. | `ToolMode.cs:150-275`, `IToolActionEvents.cs` |
| Can scripts use Sandbox's wire ports? | Yes. `SignalOutput`, `[SignalOutput]` and `[SignalInput]` are public, and `SignalSystem` finds ports through `TypeLibrary`, which sees script types. | `SignalOutputAttribute.cs:10`, `SignalSystem.Ports.cs:150-196` |
| Do dupes keep script components? | Yes. The Duplicator serializes GameObject JSON, including every component's `[Property]`, and components are found by class name. | `DuplicationData.cs`, template comment in `PetMelon.csx` |
| UI in scripts? | There's no `.razor`. Build `Panel`s in code and load a `.scss` asset with `StyleSheet.Load(...)`. A tool's custom settings use `ICustomSettingsSheet.BuildSettingsSheet(Panel)`. Plain settings are `[Property]`, which the host renders. | `FingerPoser.csx:7,35-57`, `UI/Widgets/UISheet.cs:10` |
| Can one addon depend on another? | Not documented, so **we don't depend on it**. Each addon is self-contained, and shared helpers are generated into each addon with its prefix (see Repository). | sbox-docs has no addon-dependency feature |
| Will DarkRP Next permissions apply automatically? | Yes. DarkRP Next's BuildAccess already listens to `IToolActionEvents`, so our tools inherit its rules as long as they call `FireToolAction`. | `darkrp_next/Code/Roleplay/Modules/BuildAccess/Server/DrnBuildAccess.Server.cs` |
| Does DarkRP Next load `.csx` addons? | Yes, through `ParentPackage: "local.darkrp_next"`. | `darkrp_next/Examples/Addons/BellSquare/*.sbproj`, `Docs/Addons/BellSquare.md` |
| How do we test scripts offline? | Compile the `.csx` files as ordinary C# against the engine assemblies, the same approach as DarkRP Next's `ServerTests/Addons/Check.ps1`. | `Docs/Addons/BellSquare.md` ("Isolated verification") |

## Addon rules
1. **Never edit Sandbox.** Extend only its public surface: `ToolMode`, `IToolActionEvents`, Signals attributes, `DuplicationData`, undo, `Ownable`/`HasAccess`, `ICustomSettingsSheet`, Theme.
2. **Same layout in every addon:** `Assets/<addon>/{Shared,Server,Client}/`. Execution and policy go in `*.server.csx`, which runs only on the host. Client code only presents things and sends requests. **The host validates every action** (actor, ownership, limits, rate), and a refusal returns a **reason code** that the client shows as one short English line.
3. **Naming:** types are prefixed per addon (`Circuit*`, `Blueprint*`, `Stack*`, `Align*`, `Access*`, `Safeguard*`, `Sign*`, `Surface*`). Commands are lowercase (`circuit_*`, `blueprint_*`, `stack_*`, `align_*`, `access_*`, `safeguard_*`, `sign_*`, `surface_*`). Localization keys look like `circuit.tool.wire.name` in `Assets/<addon>/<addon>.lang`. Preferences are `buildkit.<addon>.*`. Types are PascalCase and private fields camelCase. Port ids, class names and `[Property]` names don't change once released, because saves and dupes depend on them.
4. **Unified UI built from data:** plain tool settings are `[Property]` on the `ToolMode`, rendered by the host: Sandbox's tool menu and presets today, DarkRP Next's tool sheet later. Custom panels exist only where data alone can't work: the wire port picker, Chip editor, Blueprint browser and Align construct list, via `ICustomSettingsSheet`. One shared look:
   - The same hint row, ghost tint (valid/invalid), selection outline, status chip and refusal toast.
   - Colours come only from Sandbox Theme tokens, never inline.
   - Selection never resizes anything, and no key is hard-coded.
5. **Host checks.** Keep Sandbox ownership, targeting, action and quota checks. A consuming host can install an additional Safeguard veto. Check all affected existing targets again before deferred writes. A grant cannot override a stock refusal.
6. **Docs per addon:** `README.md` (player guide), `Docs/Architecture.md` (public API: name, side, signature, example), `CHANGELOG.md`.
7. Commits are small and each one works. "Done" means seen working in game, not just compiling. Local git only; nothing is pushed or published without the user's go-ahead.

## Repository
One git repo, `buildkit/`:
```
buildkit/
  README.md  LICENSE (MIT)  THIRD_PARTY_NOTICES.md  Docs/{Rules.md, Style.md}
  shared/       Kit.csx.tmpl, server/, tests/, addon-tests/
  play/         play.sbproj and links to addon scripts and tests on main
  tools/        Sync-Shared.ps1, Check.ps1, Open-Play.ps1, Test.ps1
  integration/  Tests/ and Docs/Scale.md
  circuit/      circuit.sbproj, Assets/circuit/, Tests/
  blueprint/    blueprint.sbproj, Assets/blueprint/, Tests/
  stack/        stack.sbproj, Assets/stack/, Tests/
  align/        align.sbproj, Assets/align/, Tests/
  access/       access.sbproj, Assets/access/, Tests/
  safeguard/    safeguard.sbproj, Assets/safeguard/, Assets/Code/Core/, Tests/
  sign/         sign.sbproj, Assets/sign/, Tests/
  surface/      surface.sbproj, Assets/surface/, Tests/
```
Each addon uses `ParentPackage: facepunch.sandbox`. Keep references between addon types in optional host adapters and integration tests. Blueprint carries Circuit wires and Chip source through serialized `[Property]` data.

## Phase 0: Scaffold and smoke test
- Verify all eight project manifests, shared templates and links in the canonical Play project.
- Check independent loading separately from the combined mount.
- Confirm the expected tool entries, Access inventory items and one host Safeguard listener. Check script diagnostics and run the smoke tests.

## Phase 1: Align and Stack (small; they prove out the shared UI)
**Align** is one `AlignTool` with modes picked in its settings:
- **Constructs.**
  - Points: hit position, bounding-box centre, bone, attachment, midpoint/average.
  - Lines: two points, or a hit normal.
  - Planes: a normal, or three points.
  - Shown in a construct list sheet and drawn in the HUD.
- **Player limits.** Stack and Align movement sliders, typed offsets, presets, previews and host checks use ±512 units per axis. Preserve 0.125-unit free adjustments and grid snapping. Rotation stays at ±180° per axis. Offset grids allow up to 32 units and 90°. Stack places 1–10 copies per action. Align allows 0.125–16 units per movement nudge, 0.5–45° per rotation nudge, a snap grid up to 64 units, a total move of up to 512 units and a reach of 1024 units. Check typed values, sliders, presets, previews and host enforcement at both endpoints and beyond them.
- **Actions.** Move point to point, align line to line, rotate around a line by an angle, mirror across a plane, snap to grid, local/world offsets, and an optional precise nudge (step move and rotate).
- **Host.** `Align.server.csx` with ownership checks. Each action is one undo entry.

**Stack** is one `StackTool`:
- **Settings.** Count, direction (up, down, front, back, left, right) relative to the prop or the world, offset XYZ, rotation PYR, and an option to apply the rotation per item.
- **Options.** Freeze, weld chain or weld to the original, no-collide, copy material/colour/physics material.
- **Preview.** A live ghost with valid/invalid tint.
- **Host.** Queued spawn (N per tick). `StackPolicy` limits max per stack, total props and rate. One undo group, with owner set.

## Phase 2: Circuit core

The dedicated Circuit tab has 93 searchable rows. Wire, Expression chip and Door are the three top actions. Selecting one of 24 device families or 66 gates equips its placement tool and opens its settings directly. Align, Stack and Blueprint remain in Tools.
- **Types:** Number, Bool, String, Vector, Angle, Entity, Array, Table (`CircuitValue`). Ports are declared in each component's `DefinePorts` (scripts can't declare or read custom attributes).
- **Native bridge:** every Number and Bool port is *also* a real Sandbox signal port. Circuit gates can then drive stock thrusters, lights, wheels and motors, and stock buttons and seats can feed Circuit.
- **CircuitSystem** delivers changes with a per-tick loop guard. The target stores each wire as data. A shared `ManualLink` pair can group the two roots. Single is the default input mode. Verify Any and All on fixed boolean inputs, Sum, Min and Max on fixed number inputs, and independent removal of each source.
- **Tools:**
  - `CircuitWireTool` shows live values and lets players select ports in the settings panel or in the world. Players can pin a device and edit either end, route or appearance of an existing connection. The original stays live until the host accepts the save. Verify cancellation, stale edits, undo, tool reentry and Blueprint remapping.
  - `CircuitGateTool` places the selected gate.
  - `CircuitSpawnTool`: one spawner for non-gate components, with its settings taken from the component's `[Property]`.
- **Gates:** arithmetic, comparison, logic, memory (latch, counter), time (timer, pulse, delay), selection, trig, vector, string.

## Phase 3: Blueprint (AdvDupe2 on top of the built-in Duplicator)
Reuse `DuplicationData` and `LinkedGameObjectBuilder`, then add:
- **Selection.** Area box selection with an edge length of 32–4,096 units (512 by default, reduced by stricter host policy) and connected selection (linked, constrained, wired).
- **File library.** Named files and folders in `FileSystem.Data/blueprint/`, with import, export, rename and delete, in a browser sheet.
- **Transfer.** Chunked client → host upload and host → client download, with size and count limits from `BlueprintPolicy`.
- **Paste.** Queued (N per tick, with a progress chip), frozen, at the original position, keep or strip constraints, with a ghost preview. Each paste is one undo group. The host re-checks every component against the Duplicator's blocklist and the policy.
- **Round-trip check.** Preserve Circuit wire modes, labels and Chip source. Verify that a pasted device gets a new UUID and that its wires reference the new copies.

## Phase 4: Chip (Circuit's E2-style scripting chip)

Choose Industrial, Residential, Commercial or Underground before placing a chip. The host validates the district and loads the corresponding authored chip model. Uploads preserve the existing housing.
- **Syntax.** E2-compatible, so existing knowledge carries over:
  - Directives `@name/@inputs/@outputs/@persist/@trigger`.
  - Typed variables, if/while/for/foreach/switch, functions, `#include`.
  - Events: `tick`, `chat`, `input`.
- **Pipeline.** `ChipLexer → ChipParser → AST → ChipCompiler` (closure tree) → `ChipRuntime`, all in `*.server.csx`. Each tick has an **ops quota and a CPU-time quota** (soft and hard). Player code never reaches `Game.Scripting`.
- **Libraries.** One file each (`Shared/ChipLib.*.csx`): number, string, vector, angle, array, table, timer, entity/self, chat, holograms, applyForce, find, sound. New functions register with `[ChipFunction]`.
- **UI.** An editor sheet with syntax colours, error line markers, and save/load of files. `ChipTool` spawns the chip, and the source is stored in the chip's `[Property]`.

## Phase 5: Circuit components
Port and extend wirebox's set, using `Code/wirebox/components/*.cs` as the reference:
- Input/controls: Button, Constant, Numpad in/out, Seat Controller, PIN keypad, Fading door.
- Display/output: Lamp, Indicator, Text/Digital/Console screens, Sound emitter, Camera and Screen in Video mode.
- Sensors: GPS, Gyroscope, Speedometer, Ranger, Target finder.
- Movement/physics: Forcer, Vector thruster, Hoverball and Hydraulic controllers, Weight, Weld/No-collide latch.
- Comms: Wireless radio, Data plug/socket.

Each component is one file containing its ports and `[Property]` settings and nothing else. The catalog has 103 records, including 66 gates and 37 other records. Related modes share a device row. Chip and Fading Door use their dedicated tools. Placement goes through tool actions. Keep the 25 component prefab paths and IDs for saved builds and omit direct Entities listings. CCTV sends video to a Screen without taking over the player camera.

Use **Door** to snap a complete key lock, keypad or smart lock with handle onto a bare stock Sandbox door or an authorized world door. Verify the four hardware finishes, deny duplicate installations, check ownership, private keypad input, Wire actions and undo. Keep Fading Door behavior separate.

Apply **Fading door** to an existing ordinary prop or Build Tool blockout owned by the player. Keep its original model, transform, owner and physics. Restore its tint, alpha and collision when it closes. Undo detaches the behaviour and leaves the prop in place. Reject invalid targets without spawning a replacement.

Show an identifying symbol or short label on the front of every gate and the programmable chip without requiring the Wire tool. Keep markings centered on rotated and resized bodies. Check front and angled views and panel reuse. Use the official industrial button for Button and the office keyboard for Numpad, Numpad Out and Pod Controller. Use the official office monitor for the scrolling console. Fit live text inside its glass and keep existing flat consoles readable. Match the preview, placed model and collision on a tilted surface.

Use original Buildkit Circuit field art for devices and labeled gates. Offer Industrial, Residential, Commercial and Underground housings with the same control fit, distinct mating Plug and Socket models and a resizable Screen. Use raised physical keys and masked local entry on the Keypad. Keep access and limits on the host. Keep Sandbox unmodified and exclude third-party assets.

Render CCTV locally for its owner. Limit each viewer to two visible feeds and one capture per rendered frame. Allow one nearby feed to use 768 × 432 at up to 24 Hz. Use 320 × 180 at up to 10 Hz for other feeds. Keep the previous frame visible during quality changes. Preserve physical picture dimensions. Release immediately on lost access. Check both targets for starvation, release on lost ownership and the absence of first-person arms while the world player remains visible.

Offer **TV size (×)** only for `display.monitor`. Support a slider and typed values from 0.5 to 2 with 1 as the default. Scale all three axes together. Check the preview, placed body, collision, picture alignment and Blueprint round trip at 0.5×, 1× and 2×. Also check that an existing 3× TV keeps its picture and size after restore.

## Phase 6: DarkRP Next (later, as a separate task)
- Mount the same four addons with `ParentPackage: local.darkrp_next`. No fork is needed, because BuildAccess's `IToolActionEvents` checks already apply.
- In DarkRP Next, a small `Modules/Buildkit` adapter sets the four `<Addon>Policy` values (job permissions, limits, costs) and shows our custom sheets in its tool UI with Drn Theme tokens.
- That work follows DarkRP Next's role ownership (Addons, Protection, UI Tools).

## Order and parallelism
Phase 0 → (Phase 1 Align and Stack ∥ Phase 2 Circuit core) → (Phase 3 Blueprint ∥ Phase 4 Chip) → Phase 5 → Phase 6. After Phase 0, each addon folder can be built in its own session without touching another's files.

## Verification
- **Offline** Run `tools/Check.ps1` and the compiled policy tests in `safeguard/Tests/Test-Core.ps1`.
- **Play** Reuse the canonical editor. Check script diagnostics with `tools/Check.ps1 -Compile`, run `tools/Test.ps1` and record interactive and multiplayer coverage separately.
- **Align:** mirror a prop across a plane, align line to line, check undo.
- **Stack:** stack 10 props up with rotation, weld and freeze. A player request for 11 stops at 10. Check the refusal message separately with a stricter host limit.
- **Circuit:** stock button → AND gate → Lamp, and Number → stock thruster. After duplicate and paste, the wires still work.
- **Blueprint:** save a 200-prop contraption with wires and a Chip, restart the map, run a queued paste, and test the upload limit as a client.
- **Chip:** counter, hologram spinner and chat command samples. An infinite loop hits the quota without stalling the server.
- **Access** Check that Keys lock and unlock authorized doors, refuse bystanders and leave unowned bare map doors public. Check Lockpick and Hackpad against compatible locks. Verify release, tool changes and target changes cancel an attempt. With Circuit installed, check camera placement, tablet paging, ownership changes and release to standby.
- **Safeguard** Verify ownership, grant expiry, revocation and paid-object restrictions. Check denied or stale targets before each mutation, including a later target in a batch and a target changed while work was queued. Verify that unrelated untracked objects retain normal Sandbox rules. Record solo host checks separately from two-player tests.
- **UI** Verify Circuit in its own tab, Blueprint, Stack and Align in Tools, and Access in inventory at 16:9, 4:3 and 21:9. Verify Safeguard in Utilities, with no duplicate toolgun entry. Check that the host enforces permissions independently of which controls the client shows.
- Run the `sbox-publishing` skill before any Workshop upload, and only publish when the user says so.

## Performance at 64 players: fixed budgets, small items, sliced removal, fewer objects
Goal: no single frame stalls from Buildkit on a 64-player server, a bounded total host cost per fixed step (8.0 ms, see [Rules.md](Rules.md) "The host decides"), far fewer networked objects, and measured proof. The rules are in Rules.md "Heavy work runs inside a budget".

- **P1:** the shared host helpers (`shared/server`: clock, tick budget, tick meter, owner seam, owner ring, removal queue) and their stamped tests; budgets, the owner ring and sliced removal in Stack and Blueprint; the owner seam and meters everywhere.
- **P2:** Circuit wires as data (one grouping link pair per root pair, one undo token per click, drawing only while Wire is held), bus and teardown fixes; Blueprint sliced copy and strongly-connected-group reads, or their documented fallbacks.
- **P3, after data from a real server.** Evaluate replication costs, frame pacing and whether the hologram network set or shared budgets need adjustment. Keep local two-player checks separate from live-server load measurements.

Migration order:
1. Shared foundation first: `Sync-Shared.ps1` (`shared/server`, `shared/addon-tests`, `{{Folder}}`, the Skip list), the helper templates and Rules.md. Stamping only adds new files to the addons.
2. Then in parallel, each in its own folder: Stack (budgets, ring by owner, one undo listener, sliced removal, chain no-collide); Blueprint B1 (budgets, ring, the paste RPC always enqueues, sliced removal, selector skips, then the split-read and copy-merge verification tests); Align (a server-wide per-step request cap, owner seam, meter); Circuit C1 (gate and chip budgets and defaults, chip owner ring, removed-event budget, hologram removal, bus teardown, owner seam).
3. Integration alongside step 2: crowd fairness tests as each addon's owner seam lands.
4. After C1 and B1: Circuit C2 (wires as data, grouping, token undo, drawer, incompatible wire rejection) with its integration test changes in the same series; Blueprint B2 (split reads, sliced copy) rebased on C2's wire format.
5. Run the default 16-owner benchmark with `-Scale` and the strict 64-owner test separately with `-Crowd64`. Verify client behavior in a private local session.

The [64-owner simulation](../integration/Docs/Scale.md#simulated-64-owner-crowd-buildkitscalecrowdtests)
verified scheduled cleanup of 4,960 roots. A separate local guest check covered the guest-owned
wire limit, denied edits and a 200-root Blueprint Undo. See the benchmark notes for timing
variation and the limits of each check.
