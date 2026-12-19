# Buildkit code rules

These follow the DarkRP Next rules, so the addons drop into it cleanly. `tools/Check.ps1` enforces the ones marked ✔.

## Sandbox stays unedited
Buildkit extends Sandbox only through its public surface: `ToolMode`, `IToolActionEvents`, the Signals attributes, `DuplicationData`, undo, `Ownable`/`HasAccess`, `ICustomSettingsSheet`, `Notices` and the Theme. If something can't be done that way, write it down as an open item. Never copy or patch a Sandbox file.

## Layout
- ✔ Each addon is an addon project whose parent is `facepunch.sandbox`, with no `Code/` folder.
- ✔ Scripts live in `Assets/<addon>/Shared/`, `Server/` or `Client/`:
  - **Shared**: components and tools that exist on every machine (anything with `[Sync]`, `[Rpc]` or `[Property]`).
  - **Server**: `*.server.csx` only. Rules, limits and every action that changes the world. These files run only on the host and are never sent to clients.
  - **Client**: presentation only (panels, sheets, HUD pieces).
- Shared code reaches the host side only through `<Prefix>Host.Hooks()` (see below). Shared code never names a server type, because clients don't have those files.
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
- **Declarations:** no `struct` (class and enum only), no generic methods (`void X<T>()`), and no custom attribute classes. Attribute arguments must be literals: `[Range( 0, 8 )]` works, `[Range( 0, MaxSlot )]` with a const doesn't.
- **Properties:** `{ get; set; }` and `{ get; private set; }` auto-properties work (both are used in passing addon code). `{ get; }` fails; for read-only, use a backing field with an expression-bodied getter.
- **Types:** `Func` with 5 or more type arguments, `Action` with 4 or more, value tuples in generics (`Queue<(double, double)>`) and `GameObjectSystem<ScriptType>` are unavailable. Wrap several arguments in a small request class.
- **More blocked reflection:** `GetType()` on script types, `TypeDescription.Properties`, `ClassName` and attribute lookups.
- **Unavailable calls:** `Game.Language.GetPhrase`, `Language`, `object.ReferenceEquals`, `Vector3.IsValid()` and `go.HasAccess( caller )`.
  - Text: scripts can't translate text themselves, so put player text in phrases the engine resolves (titles, hints, notices). `ToolStatus` text isn't translated.
  - Instead of the others: use `==`, `float.IsFinite` on each axis, and `ToolMode.CanTarget` or `OwnableExtensions.HasAccess( go, caller )`.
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
- **No threads and no async.** Scripts run on the main thread only. `Task.Run`, `Task.Delay`, `Task.FromResult`, `await` (including `GameTask.Yield`/`WorkerThread`), `System.Threading.Tasks.Parallel`, `Thread`, `lock`, `Interlocked` and `System.Collections.Concurrent` all compile, then throw "unavailable" when they run. The engine's own helpers are blocked too: `GameTask` (`RunInThreadAsync`, `Delay`, `WaitAll`) and `Sandbox.Utility.Parallel` (`For`, `ForEach`) are "unavailable in this script module" (all checked 26.12.18). To keep a tick cheap, slice big work across ticks within a per-tick budget, the way pastes, stacks and chips do. Physics, networking and rendering already run on the engine's own threads.
- **Engine checks:** setting `WorldPosition` to NaN throws. Check that every client vector and angle is finite before using it.
- **One error, many messages:** an error in one file shows up as "requires unavailable type" or "depends on pending declaration" in every file that uses its types. Find the first real error.

## The host decides
- Every action goes owner → `[Rpc.Host( NetFlags.OwnerOnly )]` → `FireToolAction()` → `CanTarget()` → a `<Prefix>Host.Hooks()` hook → act → `SetOwner`, `Track`, `AddUndoObject` → `FirePostToolAction()`.
- Never trust a value from the client. Clamp it, check it, or recompute it on the host.
- A refusal is a reason code (a phrase key such as `stack.refuse.limit`), sent with `<Prefix>Refuse.Send`. The player sees one short line.
- Limits and permissions come from `<Prefix>Policy` on the host. Defaults are permissive in Sandbox, and DarkRP Next replaces them.

## Names
- ✔ Every top-level type starts with the addon prefix: `Circuit`, `Blueprint`, `Stack`, `Align` (interfaces: `ICircuit…`).
- Console commands are lowercase: `circuit_*`, `blueprint_*`, `stack_*`, `align_*`. Saved preferences use `buildkit.<addon>.*`.
- ✔ Text the player sees is a phrase from `Assets/<addon>/<addon>.lang` (prefix `<addon>.`), written as `"#<addon>.key"`. English only for now.
- PascalCase types and members, camelCase private fields, `_camelCase` only where Sandbox's own pattern needs it.
- **Stable forever once released:** `[ClassName]`, component class names, `[Property]` names, port ids and phrase keys. Saves and blueprints depend on them.

## Shared look
- ✔ Anything shared between the addons is written once in `shared/*.tmpl` and stamped into each addon by `tools/Sync-Shared.ps1`. Never hand-edit a generated `<Prefix>Kit.csx`.
- See [Style.md](Style.md) for how the tools look and behave.

## Docs and commits
- Each addon keeps `README.md` (player guide), `Docs/Architecture.md` (public API: name, side, signature, example) and `CHANGELOG.md` up to date.
- Small commits, each one working. Run `tools/Check.ps1` before committing.
- "Done" means seen working in game, not just compiling.

## Tests
- Every behaviour has a play-mode test in `<addon>/Tests/<Prefix><Thing>Tests.csx`: a `public static class` with `public static string Run()` that returns `""` when it passes, or the failures. Collect checks with `<Prefix>Check` (`True`, `Equal`, `Near`).
- Tests run in the harness editor while it plays, so they have a host, the local player and Sandbox's systems. Test the host logic directly: spawn objects, call the host hooks and server functions, and check the world afterwards. Clean up what a test spawns.
- A test is synchronous (one `Run()` call). Anything that must wait for physics should be split so the waiting part is checked by its own test.
- `tools/Test.ps1` must pass with zero failures before a change counts as done. Whatever needs real mouse or keyboard input is listed in the addon's README as "not automated" with how to check it by hand.
- **Scale benchmarks are opt-in.** `integration/Tests/BuildkitScale*` build thousands of objects, so `Test.ps1` leaves them out unless you pass `-Scale`. Run them when you change something on a hot path, not on every check.
- **Warnings and errors fail the run.** `Check.ps1 -Compile` and `Test.ps1` read the editor console for the run's window and fail on every warning or error that isn't engine noise. Fix the cause; don't silence it. When a test drives a failure path on purpose, list the exact line it logs in `<addon>/Tests/ExpectedConsole.txt` (one regex per line, with a `#` comment naming the test and saying why). A line that repeats is shown once with an ` (xN)` suffix; the expected-line check ignores that suffix.
- Every `StyleSheet.Load( "/<addon>/…" )` path must exist under `Assets/`. `Check.ps1` checks this, because the harness can't load addon stylesheets.
