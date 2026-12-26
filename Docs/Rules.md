# Buildkit code rules

These follow the DarkRP Next rules, so the addons drop into it cleanly. `tools/Check.ps1` enforces the ones marked ✔.

## Sandbox stays unedited
Buildkit extends Sandbox only through its public surface: `ToolMode`, `IToolActionEvents`, the Signals attributes, `DuplicationData`, undo, `Ownable`/`HasAccess`, `ICustomSettingsSheet`, `Notices` and the Theme. If something can't be done that way, write it down as an open item. Never copy or patch a Sandbox file.

## Layout
- ✔ Each addon is an addon project whose parent is `facepunch.sandbox`, with no `Code/` folder. An addon ships no compiled code of its own.
- ✔ Scripts live in `Assets/<addon>/Shared/`, `Server/` or `Client/`:
  - **Shared**: components and tools that exist on every machine (anything with `[Sync]`, `[Rpc]` or `[Property]`).
  - **Server**: `*.server.csx` only. Rules, limits and every action that changes the world. These files run only on the host and are never sent to clients.
  - **Client**: presentation only (panels, sheets, HUD pieces).
- Shared code reaches the host side only through `<Prefix>Host.Hooks()` (see below). Shared code never names a server type, because clients don't have those files.
- Safeguard also provides compiled host sources under `safeguard/Assets/Code/Core`. Keep these and any compiled physics sources outside the Play junction and the Sandbox addon resource list. Run `pwsh -NoProfile -File safeguard/Tests/Test-Core.ps1` for the core policy and sharing checks. Verify the compiled physics sources separately against the installed engine API.
- One concept per file. The file name is the type name.

## What `.csx` scripts can't do (found by testing in the 26.12.18 engine)
The script compiler accepts a subset of C#, and Sandbox's compiled code can do things scripts can't. Check new constructs with `tools/Check.ps1 -Compile` before relying on them.
- **No interfaces and no abstract classes.** Classes, sealed classes, `virtual`/`override` methods, components and static classes all work.
- **Static classes hold only methods, consts and `static readonly` fields.** No static properties and no mutable static fields. To keep shared state, put a `static readonly` holder object in a private field and expose it through a static method (`<Prefix>Host.Hooks()`).
- **No static method groups as delegates.** Write a lambda with typed parameters: `( Connection caller, GameObject target ) => X.Probe( caller, target )`, not `X.Probe`.
- **No `Painter`**, so a script tool can't override `DrawHud`. Sandbox's own crosshair already turns red when `IsValidState` is false, and world visuals go through components (ghost models, line renderers).
- **Most of `TypeDescription` is blocked** (`Name`, `TargetType`, …). Don't find types by reflection; connect pieces explicitly.
- **Shared code reaches the host through hooks.** `Shared/<Prefix>Host.csx` declares a `<Prefix>HostHooks` class of `Func<…>` properties. `Server/<Prefix>ServerHost.server.csx` assigns them in its startup statements. On clients the hooks stay null, so a tool calling one checks for null and refuses with `<addon>.refuse.unavailable`.
- A compile error only shows as a console warning such as `circuit/shared/x.csx(5,1): …`. The editor's own `LastCompileSucceeded` covers compiled code only. `Check.ps1 -Compile` is the real check.
- The editor does not see edits or new files behind the Play junctions, only files directly in `play/`. `Check.ps1 -Compile` and `Test.ps1` queue what changed for the engine to reload before starting Play (`tools/Refresh.cs`), so no restart is needed. A manual Play session shows the code as of the last such run. A script that fails to compile keeps its last good version loaded.
- ✔ **No `GameObjectSystem` in a script.** It can stop the scene loading. Use a component. The check allows the two Safeguard startups, Play's `BuildkitSafeguardStartup` and `CircuitStartup`, which load today. `CircuitStartup` is there because Access asks Circuit's door service on servers where no Circuit part was ever placed.
- **Play lock.** Waiters are served in arrival order. Hold `play/.lock` only while driving the editor, never while reading or editing. A hand-made lock expires after 5 minutes.
- **Declarations:** no `struct` (class and enum only), no generic methods (`void X<T>()`), and no custom attribute classes. Attribute arguments must be literals: `[Range( 0, 8 )]` works, `[Range( 0, MaxSlot )]` with a const doesn't.
- **Properties:** `{ get; set; }` and `{ get; private set; }` auto-properties work (both are used in passing addon code). `{ get; }` fails; for read-only, use a backing field with an expression-bodied getter.
- **Types:** `Func` with 5 or more type arguments, `Action` with 4 or more, value tuples in generics (`Queue<(double, double)>`) and `GameObjectSystem<ScriptType>` are unavailable. Wrap several arguments in a small request class.
- **No `yield`.** A method with `yield return` mounts, and throws "This syntax is not supported" when it is first called. Return a list. `Check-Steam.ps1` refuses it.
- **No tuple types, not even as a return type:** `(float, float) Size()` fails the whole script build, and the error names other files. The game may then disable other people's addons as well as yours. Use `out` parameters or a small class.
- **More blocked reflection:** `GetType()` on script types, `TypeDescription.Properties`, `ClassName` and attribute lookups. For a component's exact type name use its `ToString()`: `Serialize()` returns null for one marked `NotSaved` or `NotCloned`.
- **Declare the type of what goes into an `out` or `ref` call of your own:** with `var part = id?.Split( '#' )[0]`, a later `Number( "a." + part, out var x )` throws when the method first runs; `string part` works. The offline compile does not see it.
- **Unavailable calls:** `Game.Language.GetPhrase`, `Language`, `object.ReferenceEquals`, `Vector3.IsValid()` and `go.HasAccess( caller )`.
  - Text: scripts can't translate text themselves, so put player text in phrases the engine resolves (titles, hints, notices). `ToolStatus` text isn't translated.
  - Instead of the others: use `==`, `float.IsFinite` on each axis, and `ToolMode.CanTarget` or `OwnableExtensions.HasAccess( go, caller )`.
- **`Application` is unavailable in script modules** (found 26.12.19): reading `Application.IsDedicatedServer` throws `Name 'Application' is unavailable in this script module`, worst from engine callbacks — Circuit's `CircuitView.Near` used it and in a real game no wire or screen drew while every harness test passed. The whole answer is the scene's camera: no camera (a dedicated server, a cameraless editor) means no view and nothing to draw.
- **`Component.IsDestroyed` doesn't resolve from scripts** (on a derived script type it reads as an unavailable member). Use `component.IsValid()` and `component.GameObject.IsDestroyed`; `GameObject.IsDestroyed` itself is fine.
- **`Rigidbody.Joints` / `Collider.Joints` list a fresh joint only once physics has processed it** (a frame later, and never for a switched-off one). A `Joint` component itself names both ends (`GameObject` and `Body`) and is there at once, so walk `Joint` components when you need same-frame joints (Blueprint's copy and Circuit's grouping do).
- **Some failures happen only at run time.** These compile but throw when they run, so only `tools/Test.ps1` catches them:
  - tuple literals and deconstruction;
  - target-typed `new()` passed as an argument;
  - `SteamId` conversions (use `Connection.Id`);
  - explicit interface methods called through the interface;
  - extension-method syntax on Sandbox's own extensions;
  - lambdas that capture a script instance in a derived component;
  - `Game.Language.GetPhrase` in any form, and `GetType()` on a caught exception (read `e.Message` only);
  - an `int` literal, or `cond ? x : null`, passed to a method overloaded on several types ("call is ambiguous"): write `12.0`, or cast the conditional.
  - `Enum.GetValues( typeof( T ) )` (use `Enum.GetValues<T>()`), `TypeDescription.IsAbstract`, `.GameObject` read on a `GameObject`, `LimitsSystem.Current` and other internal systems' static `Current` (use `scene.GetSystem<T>()`), and `ReferenceEqualityComparer`. A member a script can't use makes its whole method throw, even when that line isn't reached, so keep such calls in their own small method;
  - LINQ over `SerializedProperty` lists (`Select` fails to infer); use a plain `foreach`.
- **More unavailable types and calls:** `ICameraModifier` and `CameraView` (use `Local.IPlayerEvents.OnCameraPostSetup( CameraComponent )` and set the camera's transform and field of view), and `ConsoleSystem`, so ConVars can't be read by name. Public statics of Sandbox's internal classes (such as `LimitsSystem.MaxPropsPerPlayer`) can be read, but they may change with Sandbox updates.
- **Text in UI:** `Label.Text = "#addon.key"` and `TextEntry.Placeholder = "#addon.key"` are translated by the engine. `ToolStatus` text and `Notices.AddNotice` labels are not (`Tokenize = false`), so give them literal text or turn tokenizing back on for the label. `UIButton.MakeIconOnly()` copies the resolved label into `Tooltip`, so set `Tooltip = "#addon.key"` again afterwards.
- **Unavailable types:** `SerializedProperty` can't be named and its `Name` can't be read (hold the list in a `var`, count rows), non-generic `ICollection` (use `IEnumerable<object>`), and `System.Runtime.CompilerServices.RuntimeHelpers`.
- **Equality:** `==` between two `object`-typed references compares strings by value, and there is no reference-identity comparer, so scripts can't tell one string object from an equal copy. `HashSet<object>` still keeps instances of script classes apart.
- **Use supported main-thread continuations.** A mounted Sandbox addon component can call `await Task.Frame()` inside an async instance method. This is the component's protected task source. An external script cannot fetch it from a component. The mounted Play probe also awaited `BuilderBuildQueue.Prewarm` successfully. Direct script calls to `GameTask.Yield()` and `GameTask.MainThread()` were unavailable on the tested build. In editor code a task yield can resume within the same frame. Check actual frame advancement for render and teardown boundaries.
- Keep engine work on the owning thread. Split expensive operations at safe boundaries, validate lifetime and ownership again on resumption, and never wait synchronously for a task. Keep authoritative simulation, per-player fairness and load checks in the fixed-step scheduler. Awaiting a frame does not make a single expensive engine call interruptible. Verify script support in a mounted addon before relying on an API.
- **Engine checks:** setting `WorldPosition` to NaN throws. Check that every client vector and angle is finite before using it.
- **One error, many messages:** an error in one file shows up as "requires unavailable type" or "depends on pending declaration" in every file that uses its types. Find the first real error.

## The host decides
- Toolgun actions go owner → `[Rpc.Host( NetFlags.OwnerOnly )]` → `FireToolAction()` → `CanTarget()` → a `<Prefix>Host.Hooks()` hook → act → `SetOwner`, `Track`, `AddUndoObject` → `FirePostToolAction()`.
- Put optional Safeguard bindings in the consuming host. Keep an addon usable when the binding is absent. An installed binding can veto an operation, never grant authority that Sandbox or the addon withheld.
- Generate `<Prefix>BuildGuard` for Circuit, Blueprint, Stack and Align from `shared/server/BuildGuard.server.csx.tmpl`. The host installs a rule object with `Use( <Prefix>BuildRule rule )`; `Install( System.Func<Connection, GameObject, bool, bool> check )` is the older delegate form and still works. In `Allows( caller, target, duplicate )`, pass `true` for a duplication source and `false` for an edit. Preserve stock rules for unrelated untracked roots and refuse stale tracked roots.
- Resolve the authenticated caller and every affected existing target on the host. Include old endpoints that a replacement will disconnect. Recheck the full set before committing deferred work. A stale target, revoked authorization or failed callback must stop the affected operation before it writes.
- Keep Safeguard ownership registration on trusted host creation paths. Client previews and pre-tool events alone cannot authorize a write.
- Use `safeguard_*` for addon-owned physics tags. Keep native Sandbox tags unchanged. Map other game-specific tags in the consuming host and configure the same values on every peer before use. Safeguard physics and ghosting must work without the optional tool adapter. Keep the host authoritative and isolate any client presentation. Restore only state the feature owns. Keep roleplay configuration and UI in the consuming game.
- Never trust a value from the client. Clamp it, check it, or recompute it on the host.
- A refusal is a reason code (a phrase key such as `stack.refuse.limit`), sent with `<Prefix>Refuse.Send`. The player sees one short line.
- Limits and permissions come from `<Prefix>Policy` on the host. Defaults are permissive in Sandbox, and DarkRP Next replaces them.
- **Buildkit's host time per fixed step is a fixed budget: 8.0 ms.** That is the Buildkit total: the sum of the steady lanes below (Circuit gates 2.0, Chip 2.5, Circuit grouping 0.25, Blueprint paste 1.5, Blueprint copy 1.0, Stack copies 0.75 = 8.0 ms), and the number the 64-player promise is written against — 40% of a 20 ms tick at 50 Hz. The event lanes are listed separately in the same table and are not part of that total: Chip `removed` events 2.0 ms and the three removal lanes 1.25 ms (Circuit 0.5, Blueprint 0.5, Stack 0.25), 3.25 ms together — so on a step where every lane runs, the lane limits add up to 11.25 ms. The event lanes only run after a load, an undo or a mass teardown, and removal lanes skip catch-up steps, so a steady step spends only the 8.0 ms. Read the tick rate at run time (`Time.Delta` in `OnFixedUpdate`), never hard-code it. Each lane's limit is a `<Prefix>Policy` value, so a host can lower or raise it (0 or less lifts a limit). The worst single step is the lane limits plus one bounded item per active lane: about 8 + 0.1 + 5 + 5.6 + 0.3 + 3 × 1 ≈ 22 ms on harness numbers.

| Lane | Policy value (default) | Owner | Item cap (the one item always admitted) |
|---|---|---|---|
| Circuit gates | `CircuitPolicy.MaxWorkMsPerTick` 2.0 ms, `MaxWorkMsPerOwnerPerTick` 1.0 | circuit | one gate evaluation ≈ 0.023 ms; `MaxEvaluationsPerTick` and `MaxWorkPerTick` 4000 stay as guards |
| Chip | `CircuitChipPolicy.ServerTimePerTickMs` 2.5 ms, `OwnerTimePerTickMs` 1.0 | circuit | one run: `TimePerRunMs` 5, `OpsPerTick` 1200 |
| Chip `removed` events | `CircuitChipPolicy.RemovedEventMsPerTick` 2.0 ms | circuit | one run |
| Circuit removal | `CircuitPolicy.RemovalMsPerTick` 0.5 ms | circuit | one root |
| Circuit grouping | `CircuitPolicy.GroupMsPerTick` 0.25 ms, `GroupChecksPerTick` 32 | circuit | one check, or one new pair (about 1.5 ms — two new objects; the step's first pair is always admitted) |
| Blueprint paste (Bulk) | `BlueprintPolicy.PasteMsPerTick` 1.5 ms; `ServerPasteObjectsPerTick` 32, `PrepareObjectsPerTick` 8 | blueprint | one read slice: `ReadSliceObjects` 8 (refused past `MaxGroupObjects` 24) |
| Blueprint copy (Bulk) | `BlueprintPolicy.CopyMsPerTick` 1.0 ms | blueprint | one batch of `CopySliceRoots` 16 |
| Blueprint removal | `BlueprintPolicy.RemovalMsPerTick` 0.5 ms | blueprint | one root |
| Stack copies (Bulk) | `StackPolicy.CopyMsPerTick` 0.75 ms; `SpawnsPerTickTotal` 16, `SpawnsPerTick` 4 | stack | one copy ≈ 0.3 ms |
| Stack removal | `StackPolicy.RemovalMsPerTick` 0.25 ms | stack | one root |
| Align requests | `AlignPolicy.MaxRequestsPerTickTotal` 8 per step server-wide, `MaxRequestsPerSecond` 10 per player | align | one request |
| Removal objects (every addon with a queue) | `<Prefix>Policy.RemoveObjectsPerTick` 64 objects, `ImmediateRoots` 8 | each | per fixed step, counting descendants and ManualLink partners |

The undo burst at hand-over draws from the addon's removal window for the current step, not extra time. Work done in RPCs is carried into the next window of its lane, at most one full limit. Client wire drawing (`CircuitWireDrawer`, 256 near tests and 2000 lines per frame) is client time and isn't in the total.

## Heavy work runs inside a budget
The stamped host-only helpers in `Assets/<addon>/Server/` (from `shared/server/`) do the bookkeeping: `<Prefix>Clock`, `<Prefix>TickBudget`, `<Prefix>TickMeter`, `<Prefix>Owners`, `<Prefix>OwnerRing`, and `<Prefix>RemovalQueue`/`<Prefix>Removal` (Align has no TickMeter and no removal queue).
- **Every per-tick loop runs in a `<Prefix>TickBudget` lane** whose limit comes from the Policy. Open it once per step with `Begin( limit, skip )` and check `Has()` before each item; time items with `Mark()`/`Charge()`, or charge an item whose milliseconds are already known with `ChargeMs( ms )`. The first item of a window always runs, even when carry-over already filled the window (so a lane that carries time over never stalls); later items only while time is left, so a lane never spends more than its limit plus one item. A cheap sweep may check `Has()` every 16 items and charge once per batch.
- **Every item kind has a stated hard cap** (objects per read slice, ops per chip run, objects per removal step …), written in the Policy and the README, so "limit plus one item" is a number.
- **RPC work calls `ChargeOutside( ms )`.** It is taken from the lane's next window, at most one full limit.
- **Bulk and Removal lanes skip catch-up steps.** The addon's fixed update calls `<Prefix>TickMeter.BeginTick( Time.Delta * 1000 )` first and `EndTick()` last; `BeginTick` returns true when the engine runs a second step in the same frame, and those lanes open with `skip` set.
- **Turns go round by owner** with `<Prefix>OwnerRing`: serve `At( 0 )`, then `Served( owner )`, so each step starts after the last owner served. An owner leaves the ring when its queue empties.
- **Keep immediate destruction within the addon allowance.** Circuit and Stack use `ImmediateRoots`. Blueprint queues every batch. For direct player Undo, cancellation and rollback, hand queued batches to `<Prefix>Removal.Take`. It marks each root `NotSaved` and disables it immediately, including a root already queued for bulk cleanup. This keeps the entire subtree inert while destruction waits. A normal handover can run one removal step within the available window. Send the addon’s `removing` notice when 32 or more roots were taken.
- **Schedule mass cleanup with `<Prefix>Removal.EnqueueBulk( roots, owner )` only when delayed deactivation is safe.** Submission snapshots unique root references and counts them as pending. Roots can still render, simulate, collide and be saved until their owner’s turn. `Step` charges the work of marking, disabling and destroying each root to the existing removal lane. Never use this for a player Undo, a permission rollback or an operation requiring immediate isolation.
- **Share one removal window per fixed step.** Rotate owners and keep each root whole. Blueprint serves its oldest batch first per owner. For direct handovers, Blueprint removes each batch in reverse order and the other queues serve newest first. All bursts and `Step` calls share `RemoveObjectsPerTick`, counting descendants and ManualLink partners. The first root can exceed the cap. Charge the walk even when a later root has to wait. Bursts between steps use the remaining window and carry their cost forward through `ChargeOutside`. Pending objects still count toward Sandbox’s prop limits until gone.
- **Never cancel a Sandbox undo entry** (it would get stuck). Remove the hidden bundle holder as usual and queue its members.
- **Reject a target flagged `NotSaved` by another addon.** Check the local removal queue too. Scheduled bulk membership is local to the owning addon. Other addons cannot rely on the flag until that root reaches its removal step.
- **Read time only through `<Prefix>Clock.Now()`**, never a Stopwatch of your own or `Time.Now` for budgets, so tests can drive time with `<Prefix>Clock.State().Override` (and clear it in a finally block).
- **Simulated owners only through `<Prefix>Owners`, in tests.** Production code asks `<Prefix>Owners.Connected( id )` and `KeyOf( go, fallback )` instead of `Connection` directly; only tests write to the seam, and they `Clear()` it afterwards. Scripts can't create a `Connection`.
- The removal queue calls `GameObject.Destroy()`. It sets `IsDestroyed` immediately and retires the object at the start of the next frame. The time charge measures the call. The object cap bounds the deferred work. Disabling a root makes its subtree inactive and a host physics trace passes through. `Enabled` replicates. Use `FindMode.EverythingInSelf` to find inactive components. A `NotSaved` root serializes to null and a parent omits such children. Only manually created physics worlds support `PhysicsWorld.Step`. Script hotload can lose pending queues during development. Previously disabled roots stay inert, while bulk roots awaiting their turn can remain active.
- In a two-player local check, a Blueprint player Undo disabled all 200 pasted roots on the host. The guest reported those same 200 IDs inactive before they disappeared. The unrelated reference object survived. This covered direct Undo with deferred destruction. The scheduled bulk check measures host work separately.
- Open items:
  - Sandbox's `UndoSystem.Entry.Run`, `CleanupSystem` and the Duplicator's undo destroy everything in one frame, and `UndoSystem` is internal, so those stay one-frame; Buildkit only makes each object cheaper.
  - Circuit uses `ManualLink`'s public `SignalSource`/`SignalTarget` as a StampWire sentinel; ask Facepunch for a contraption edge that can't be stamped.
  - Whether `DestroyImmediate` replicates destruction on a network-spawned root remains unverified. Keep using `Destroy()` for queued removal.

## Names
- ✔ Use the addon prefix for top-level Sandbox scripts and tests. The prefixes are `Circuit`, `Blueprint`, `Stack`, `Align`, `Access` and `Safeguard`. The compiled Safeguard API uses the `Buildkit.Safeguard` namespace.
- Console commands are lowercase: `circuit_*`, `blueprint_*`, `stack_*`, `align_*`, `access_*`, `safeguard_*`. Saved preferences use `buildkit.<addon>.*`.
- ✔ Text the player sees is a phrase from `Assets/<addon>/<addon>.lang` (prefix `<addon>.`), written as `"#<addon>.key"`. English only for now.
- PascalCase types and members, camelCase private fields, `_camelCase` only where Sandbox's own pattern needs it.
- **Stable forever once released:** `[ClassName]`, component class names, `[Property]` names, port ids and phrase keys. Saves and blueprints depend on them.

## Shared look
- ✔ Anything shared between the addons is written once in `shared/` and stamped into participating addons by `tools/Sync-Shared.ps1`, which replaces `{{Prefix}}`, `{{Addon}}` and `{{Folder}}`. Never hand-edit a generated file:
  - `shared/*.tmpl` → `Assets/<addon>/Shared/<Prefix><Name>` (`<Prefix>Kit.csx`, sent to everyone);
  - `shared/server/*.tmpl` → `Assets/<addon>/Server/<Prefix><Name>` (host only, addons only);
  - `shared/tests/*.tmpl` → `Tests/<Prefix><Name>` (the four building addons, Safeguard and integration);
  - `shared/addon-tests/*.tmpl` → `Tests/<Prefix><Name>` (addons only, testing the `shared/server` helpers).
  - An addon's `Skip` list in `Sync-Shared.ps1` leaves out templates it has no use for (Align: the removal queue and the owner ring, and their tests).
- Safeguard uses the test template only. Access has its own checks. Neither needs the toolgun HUD or removal queue.
- See [Style.md](Style.md) for how the tools look and behave.

## Docs and commits
- Each addon keeps `README.md` (player guide), `Docs/Architecture.md` (public API: name, side, signature, example) and `CHANGELOG.md` up to date.
- Small commits, each one compiling. `tools/Check.ps1` and the tests run once, when all changes of the batch are in, not before each commit.
- "Done" means seen working in game, not just compiling.

## Tests
- Every behaviour has a play-mode test in `<addon>/Tests/<Prefix><Thing>Tests.csx`: a `public static class` with `public static string Run()` that returns `""` when it passes, or the failures. Collect checks with `<Prefix>Check` (`True`, `Equal`, `Near`).
- Tests run in the single main-branch Buildkit Play editor with all addons loaded, so they have a host, the local player and Sandbox's systems. Test the host logic directly: spawn objects, call the host hooks and server functions, and check the world afterwards. Clean up what a test spawns.
- Tests normally finish in one `Run()` call. The Wire panel click test may return `WAIT` for queued UI events. The runner allows two engine frames between calls and always runs cleanup. Split tests that need to wait for physics into separate checks.
- Build first, then test: all changes of the batch go in, then `tools/Test.ps1` runs once on the finished build and must pass with zero failures. After a failure, rerun only what the fix touches. Never run the full suite after a single fix. Whatever needs real mouse or keyboard input is listed in the addon's README as "not automated" with how to check it by hand.
- **Scale benchmarks are opt-in.** `Test.ps1` skips `integration/Tests/BuildkitScale*` by default. Use `-Scale` in that one pass if the batch changed a hot path. Use `-Crowd64` alone for the strict 64-owner run. It cannot be combined with `-Only`, `-Filter` or `-Scale`.
- **Warnings and errors fail the run.** `Check.ps1 -Compile` and `Test.ps1` read the editor console for the run's window and fail on every warning or error that isn't engine noise. Fix the cause; don't silence it. When a test drives a failure path on purpose, list the exact line it logs in `tools/ExpectedConsole/<addon>.txt` (one regex per line, with a `#` comment naming the test and saying why). A line that repeats is shown once with an ` (xN)` suffix; the expected-line check ignores that suffix.
- Every `StyleSheet.Load( "/<addon>/…" )` path must exist under `Assets/`. `Check.ps1` checks this on disk. Missing stylesheets in Buildkit Play fail the runtime check.
