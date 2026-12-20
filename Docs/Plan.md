# Buildkit: Circuit · Blueprint · Stack · Align for s&box

## Context
The user wants s&box versions of four classic Garry's Mod building addons, rebuilt as **four separate, clean addons that extend Facepunch's official Sandbox** and later run inside **DarkRP Next** (a sibling project, which is Sandbox unedited plus `Code/Roleplay`). They should be simple, powerful, and share one unified UI.

| Addon | Replaces (GMod) | Reference license | How we use it |
|---|---|---|---|
| **Circuit**, which includes the **Chip** scripting chip | wiremod/wire + Expression 2 | Apache-2.0 | Behaviour reference. **wiremod/wirebox** (MIT, s&box) is the code and asset reference. |
| **Blueprint** | wiremod/advdupe2 | Apache-2.0 | Behaviour reference |
| **Stack** | Improved Stacker | No license file in the repo | **Clean room**: written from the feature list only, with no code read or copied |
| **Align** | ACF-Team/precision-alignment | MIT | Code and behaviour reference |

The family name is **Buildkit**. Our code is original and MIT-licensed, and `THIRD_PARTY_NOTICES.md` credits every reference and the reused wirebox art (fasteroid, katlatze).
> Stack: whoever wrote the code, the repo grants no license, so we can't copy it. Stacking is simple to build from the feature list, so we lose nothing.

## Facts checked (no open questions left)
| Question | Answer | Evidence |
|---|---|---|
| How does an addon plug into Sandbox? | Addon project with `"Type": "addon"` and `Metadata.ParentPackage: "facepunch.sandbox"`. Logic lives in **`.csx` scripts under `Assets/`**, because addons can't ship a `Code/` folder. Circuit uses separate Gate and Component tool sheets. | Engine template `sbox/templates/sandbox.addon/` (`$ident.sbproj`, `Assets/entity/PetMelon.csx`) and `CircuitCatalogSheet.csx` |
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

## Rules for all four addons (from DarkRP Next's CLAUDE.md)
1. **Never edit Sandbox.** Extend only its public surface: `ToolMode`, `IToolActionEvents`, Signals attributes, `DuplicationData`, undo, `Ownable`/`HasAccess`, `ICustomSettingsSheet`, Theme.
2. **Same layout in every addon:** `Assets/<addon>/{Shared,Server,Client}/`. Execution and policy go in `*.server.csx`, which runs only on the host. Client code only presents things and sends requests. **The host validates every action** (actor, ownership, limits, rate), and a refusal returns a **reason code** that the client shows as one short English line.
3. **Naming:** types are prefixed per addon (`Circuit*`, `Blueprint*`, `Stack*`, `Align*`). Commands are lowercase (`circuit_*`, `blueprint_*`, `stack_*`, `align_*`). Localization keys look like `circuit.tool.wire.name` in `Localization/en/<addon>.json`. Preferences are `buildkit.<addon>.*`. Types are PascalCase and private fields camelCase. Port ids, class names and `[Property]` names don't change once released, because saves and dupes depend on them.
4. **Unified UI built from data:** plain tool settings are `[Property]` on the `ToolMode`, rendered by the host: Sandbox's tool menu and presets today, DarkRP Next's tool sheet later. Custom panels exist only where data alone can't work: the wire port picker, Chip editor, Blueprint browser and Align construct list, via `ICustomSettingsSheet`. One shared look:
   - The same hint row, ghost tint (valid/invalid), selection outline, status chip and refusal toast.
   - Colours come only from Sandbox Theme tokens, never inline.
   - Selection never resizes anything, and no key is hard-coded.
5. **Policy hooks:** each addon has one `<Addon>Policy` (limits, allowed targets, rates). It's permissive by default. Ownership and permissions come from `FireToolAction`/`CanTarget`, so whatever the host game (Sandbox or DarkRP Next) enforces applies with no extra code.
6. **Docs per addon:** `README.md` (player guide), `Docs/Architecture.md` (public API: name, side, signature, example), `CHANGELOG.md`.
7. Commits are small and each one works. "Done" means seen working in game, not just compiling. Local git only; nothing is pushed or published without the user's go-ahead.

## Repository
One git repo, `buildkit/`:
```
buildkit/
  README.md  LICENSE (MIT)  THIRD_PARTY_NOTICES.md  Docs/{Rules.md, Style.md}
  shared/            BuildkitHud.csx.tmpl, BuildkitUi.csx.tmpl, buildkit.scss   ← the single source of the shared look
  harness/           empty Sandbox addon the checks and tests open (mounts no addon, so all four compile side by side)
  tools/             Sync-Shared.ps1 (stamps shared/* into each addon as CircuitHud.csx, StackHud.csx, …), Check.ps1 (offline compile + tests)
  tests/             .NET test project that compiles every addon's .csx as C# against the engine assemblies, plus Chip lexer/parser/runtime tests
  circuit/   circuit.sbproj    Assets/circuit/{Shared,Server,Client}/  Assets/{models,materials,particles}/circuit/  Assets/entity/circuit/*.prefab  Localization/en/circuit.json  Docs/  Assets/scenes/test.scene
  blueprint/ blueprint.sbproj  Assets/blueprint/{Shared,Server,Client}/ …
  stack/     stack.sbproj      Assets/stack/{Shared,Server,Client}/ …
  align/     align.sbproj      Assets/align/{Shared,Server,Client}/ …
```
Each project starts as a copy of the `sandbox.addon` template: `ParentPackage: facepunch.sandbox`, a test scene, and `Resources` rules for addon assets. The four addons never reference each other's types. Blueprint carries Circuit wires and Chip source because they are serialized `[Property]` data.

## Phase 0: Scaffold and smoke test
- Create the repo, the four projects from the template, `shared/`, `tools/Sync-Shared.ps1`, `tools/Check.ps1`, and the tests project.
- Put one hello-world `ToolMode` in each addon, using the shared HUD.
- Pass condition: the editor opens each addon (via `sbox-cli`), all four tools show up in Sandbox's tool menu, and `Check.ps1` compiles cleanly.

## Phase 1: Align and Stack (small; they prove out the shared UI)
**Align** is one `AlignTool` with modes picked in its settings:
- **Constructs.**
  - Points: hit position, bounding-box centre, bone, attachment, midpoint/average.
  - Lines: two points, or a hit normal.
  - Planes: a normal, or three points.
  - Shown in a construct list sheet and drawn in the HUD.
- **Actions.** Move point to point, align line to line, rotate around a line by an angle, mirror across a plane, snap to grid, local/world offsets, and an optional precise nudge (step move and rotate).
- **Host.** `Align.server.csx` with ownership checks. Each action is one undo entry.

**Stack** is one `StackTool`:
- **Settings.** Count, direction (up, down, front, back, left, right) relative to the prop or the world, offset XYZ, rotation PYR, and an option to apply the rotation per item.
- **Options.** Freeze, weld chain or weld to the original, no-collide, copy material/colour/physics material.
- **Preview.** A live ghost with valid/invalid tint.
- **Host.** Queued spawn (N per tick). `StackPolicy` limits max per stack, total props and rate. One undo group, with owner set.

## Phase 2: Circuit core
- **Types:** Number, Bool, String, Vector, Angle, Entity, Array, Table (`CircuitValue`). Ports are declared in each component's `DefinePorts` (scripts can't declare or read custom attributes).
- **Native bridge:** every Number and Bool port is *also* a real Sandbox signal port. Circuit gates can then drive stock thrusters, lights, wheels and motors, and stock buttons and seats can feed Circuit.
- **`CircuitSystem` (host):** delivers on change, has a per-tick loop guard, and stores wires as `[Property]` refs plus a `ManualLink` pair, so saves and dupes keep them.
- **Tools:**
  - `WireTool`: output → input with a type check and multi-select. The wire beam uses wirebox's `wire.vpcf`.
  - `InspectTool`: live port values.
  - `GateTool`: a searchable gate list in a custom sheet.
  - `CircuitSpawnTool`: one spawner for non-gate components, with its settings taken from the component's `[Property]`.
- **Gates:** arithmetic, comparison, logic, memory (latch, counter), time (timer, pulse, delay), selection, trig, vector, string.

## Phase 3: Blueprint (AdvDupe2 on top of the built-in Duplicator)
Reuse `DuplicationData` and `LinkedGameObjectBuilder`, then add:
- **Selection.** Area box selection and connected selection (linked, constrained, wired).
- **File library.** Named files and folders in `FileSystem.Data/blueprint/`, with import, export, rename and delete, in a browser sheet.
- **Transfer.** Chunked client → host upload and host → client download, with size and count limits from `BlueprintPolicy`.
- **Paste.** Queued (N per tick, with a progress chip), frozen, at the original position, keep or strip constraints, with a ghost preview. Each paste is one undo group. The host re-checks every component against the Duplicator's blocklist and the policy.
- **Round-trip check.** Explicit tests that Circuit wires and Chip source survive.

## Phase 4: Chip (Circuit's E2-style scripting chip)
- **Syntax.** E2-compatible, so existing knowledge carries over:
  - Directives `@name/@inputs/@outputs/@persist/@trigger`.
  - Typed variables, if/while/for/foreach/switch, functions, `#include`.
  - Events: `tick`, `chat`, `input`.
- **Pipeline.** `ChipLexer → ChipParser → AST → ChipCompiler` (closure tree) → `ChipRuntime`, all in `*.server.csx`. Each tick has an **ops quota and a CPU-time quota** (soft and hard). Player code never reaches `Game.Scripting`.
- **Libraries.** One file each (`Shared/ChipLib.*.csx`): number, string, vector, angle, array, table, timer, entity/self, chat, holograms, applyForce, find, sound. New functions register with `[ChipFunction]`.
- **UI.** An editor sheet with syntax colours, error line markers, and save/load of files. `ChipTool` spawns the chip, and the source is stored in the chip's `[Property]`.

## Phase 5: Circuit components
Port and extend wirebox's set, using `Code/wirebox/components/*.cs` as the reference:
- Input/controls: Button, Constant, Numpad in/out, Pod/Keyboard controller, Camera controller.
- Display/output: Lamp, Indicator, Text/Digital/Console screens, Sound emitter.
- Sensors: GPS, Gyroscope, Speedometer, Ranger, Target finder.
- Movement/physics: Forcer, Vector thruster, Hoverball and Hydraulic controllers, Weight, Weld/No-collide latch.
- Comms: Wireless radio, Data plug/socket.

Each component is one file containing its ports and `[Property]` settings and nothing else. The Gate and Component tool sheets split the 92 parts by `IsGate`. Each part appears in exactly one searchable list. Placement goes through tool actions. Keep the 26 existing component prefabs for saved builds and omit direct Entities listings.

## Phase 6: DarkRP Next (later, as a separate task)
- Mount the same four addons with `ParentPackage: local.darkrp_next`. No fork is needed, because BuildAccess's `IToolActionEvents` checks already apply.
- In DarkRP Next, a small `Modules/Buildkit` adapter sets the four `<Addon>Policy` values (job permissions, limits, costs) and shows our custom sheets in its tool UI with Drn Theme tokens.
- That work follows DarkRP Next's role ownership (Addons, Protection, UI Tools).

## Order and parallelism
Phase 0 → (Phase 1 Align and Stack ∥ Phase 2 Circuit core) → (Phase 3 Blueprint ∥ Phase 4 Chip) → Phase 5 → Phase 6. After Phase 0, each addon folder can be built in its own session without touching another's files.

## Verification
- **Offline, every change:** `tools/Check.ps1` compiles all `.csx` and runs the tests.
- **In game, every phase:** open Sandbox with the addon through `sbox-cli`, check the script diagnostics, enter play mode and take screenshots. Do a second-client check for networking.
- **Align:** mirror a prop across a plane, align line to line, check undo.
- **Stack:** stack 20 props up with rotation, weld and freeze. Going over the limit shows the refusal line.
- **Circuit:** stock button → AND gate → Lamp, and Number → stock thruster. After duplicate and paste, the wires still work.
- **Blueprint:** save a 200-prop contraption with wires and a Chip, restart the map, run a queued paste, and test the upload limit as a client.
- **Chip:** counter, hologram spinner and chat command samples. An infinite loop hits the quota without stalling the server.
- **UI:** all four addons appear side by side in the tool menu with the same hint row, ghost tint and sheets, checked at 16:9, 4:3 and 21:9.
- Run the `sbox-publishing` skill before any Workshop upload, and only publish when the user says so.

## Performance at 64 players: fixed budgets, small items, sliced removal, fewer objects
Goal: no single frame stalls from Buildkit on a 64-player server, a bounded total host cost per fixed step (8.0 ms, see [Rules.md](Rules.md) "The host decides"), far fewer networked objects, and measured proof. The rules are in Rules.md "Heavy work runs inside a budget".

- **P1:** the shared host helpers (`shared/server`: clock, tick budget, tick meter, owner seam, owner ring, removal queue) and their stamped tests; budgets, the owner ring and sliced removal in Stack and Blueprint; the owner seam and meters everywhere.
- **P2:** Circuit wires as data (one grouping link pair per root pair, one undo token per click, one wire drawer per scene), bus and teardown fixes; Blueprint sliced copy and strongly-connected-group reads, or their documented fallbacks.
- **P3, after data from a real server:** the hologram network set, adaptive or shared budgets, frame-driven tests and real `-joinlocal` runs. Not automated until then.

Migration order:
1. Shared foundation first: `Sync-Shared.ps1` (`shared/server`, `shared/addon-tests`, `{{Folder}}`, the Skip list), the helper templates and Rules.md. Stamping only adds new files to the addons.
2. Then in parallel, each in its own folder: Stack (budgets, ring by owner, one undo listener, sliced removal, chain no-collide); Blueprint B1 (budgets, ring, the paste RPC always enqueues, sliced removal, selector skips, then the split-read and copy-merge verification tests); Align (a server-wide per-step request cap, owner seam, meter); Circuit C1 (gate and chip budgets and defaults, chip owner ring, removed-event budget, hologram removal, bus teardown, owner seam).
3. Integration alongside step 2: crowd fairness tests as each addon's owner seam lands.
4. After C1 and B1: Circuit C2 (wires as data, grouping, token undo, drawer, migration) with its integration test changes in the same series; Blueprint B2 (split reads, sliced copy) rebased on C2's wire format.
5. Last: the scale crowd benchmark and `Scale.md` numbers with `-Scale`, then the manual `-joinlocal` run.

The [64-owner harness run](../integration/Docs/Scale.md#simulated-64-owner-crowd-buildkitscalecrowdtests)
verified job completion and cleanup. The measured fixed-step cost and synchronous undo hand-over
keep the performance gate open. The manual join remains pending.
