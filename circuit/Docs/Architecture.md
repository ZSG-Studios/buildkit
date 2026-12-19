# Circuit API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

## How a value flows
1. A component sets an output (`Set( "Out", 3 )` inside `Evaluate`). If the value really changed, the port stores it, re-emits it on its native Sandbox `SignalOutput` (Number/Bool only), and calls the `OutputChanged` hook.
2. Host: `CircuitSystem.OutputChanged` hands the value to every live wire from that output. `CircuitComponent.Accept` converts it to the input's kind and reports whether the input changed. Changed targets are queued.
3. `CircuitSystem.Flush` evaluates the queue straight away, so a chain settles in the same tick. Each component evaluates at most `MaxEvaluationsPerTick` times per tick (and the whole system at most `MaxWorkPerTick` times). Anything over the limit goes to `Deferred` and carries on next tick, so a feedback loop can't hang the server.
4. Once per fixed update (`CircuitSystem.TickIfDue`, driven by any live component through the `Tick` hook), `Step` prunes dead wires, re-queues deferred components, runs thinking components (time gates), re-sends native outputs (so method-style stock inputs such as thrusters keep getting a signal) and refreshes readouts every `ReadoutEveryTicks` ticks.

Stock Sandbox wires work too: Circuit Number/Bool ports are real `[SignalInput]` properties and `[SignalOutput]` outputs, so Sandbox's own wiring connects them to buttons, lights, thrusters and so on. A stock signal arriving at a Circuit input goes through `Receive` → `InputChanged` hook → evaluation.

## Wires
A wire is a `CircuitWire` in the target's `[Property] Wires` list: input id, source component, output id, and `Link`, the target side of a `ManualLink` pair (one `circuit_link` child under each end's root, pointing at each other, so Sandbox's duplicator, undo and remover see the two contraptions as linked). The target side also has a `CircuitWireBeam` that draws the wire. Wires are saved and cloned with the object, and references are remapped to the copies. A wire whose source or link is gone is pruned and its input goes back to the default.

| Name | Side | Signature | Notes / example |
|---|---|---|---|
| `CircuitType` | Shared | `enum { Number, Bool, String, Vector, Angle, Entity, Array, Table }` | Stable values. |
| `CircuitTypes.Compatible` | Shared | `bool Compatible( CircuitType output, CircuitType input )` | Same kind, or both native (Number↔Bool). |
| `CircuitTypes.IsNative` / `Phrase` | Shared | `bool IsNative( CircuitType )`, `string Phrase( CircuitType )` | Number and Bool are native; `"#circuit.type.number"`. |
| `CircuitValue` | Shared | immutable; `Type`, `Number`, `Text`, `Vector`, `Angle`, `Entity`, `Items`, `Fields`, `IsOn` | One value on a port. |
| `CircuitValue.Of` | Shared | `Of( double )`, `Of( bool )`, `Of( string )`, `Of( Vector3 )`, `Of( Angles )`, `Of( GameObject )` | Cleans input: NaN/∞ → 0 (numbers, and each vector or angle axis), text cut to `MaxTextLength` (4096), invalid objects → null. |
| `CircuitValue.ArrayOf` / `TableOf` | Shared | `ArrayOf( IEnumerable<CircuitValue> )`, `TableOf( IEnumerable<KeyValuePair<string, CircuitValue>> )` | At most `MaxItems` (1024); nulls skipped. |
| `CircuitValue.Default` / `To` / `Same` | Shared | `Default( CircuitType )`, `CircuitValue To( CircuitType )`, `bool Same( CircuitValue )` | `To` converts Number↔Bool (non-zero is on), other mismatches give the default. `Same` compares deeply. |
| `CircuitPort` | Shared | `Id`, `Type`, `IsInput`, `Native` (bool), `Value`, `Label` | One port. Ids are saved in wires and never change. |
| `CircuitPorts` | Shared | `Input( id, type )`, `Output( id, type, native = false )`, `FindInput`, `FindOutput`, `Inputs`, `Outputs` | Declared in `DefinePorts`; lookups ignore case. |
| `CircuitComponent` | Shared | `Component` | Base of everything wireable. Override `DefinePorts`, `Evaluate`, and optionally `Thinks` + `Think( float )` and `NativeOutput( string id )`. Use `Number/Bool/Text/Vector/Angle( id )` to read and `Set( id, value )` to write. |
| `CircuitComponent.Wires` / `CatalogId` / `Readout` | Shared | `[Property] List<CircuitWire>`, `[Property] string`, `[Sync( FromHost )] string` | Saved wires, catalogue id, the host's one-line state for the inspect tool. |
| `CircuitComponent.Accept` | Shared (used on host) | `bool Accept( string inputId, CircuitValue value )` | Converts and stores; true when the input changed. |
| `CircuitComponent.Input` / `Output` / `WireInto` / `Describe` | Shared | `CircuitValue Input( id )`, `CircuitValue Output( id )`, `CircuitWire WireInto( inputId )`, `string Describe()` | `Describe()` is `"A = 1, B = 2 → Out = 3"`. |
| `CircuitComponent.RunEvaluate` / `RunThink` / `EmitNative` | Shared (called on host) | `void RunEvaluate()`, `void RunThink( float )`, `void EmitNative()` | Called by `CircuitSystem`. |
| `CircuitWire` | Shared | `Input`, `Source` (a `CircuitComponent`, typed `Component`), `Output`, `Link`, `IsLive` | See Wires. |
| `CircuitWireBeam` | Shared | `Component`; `[Sync] From`, `To` | Draws a wire. |
| `CircuitCatalogEntry` | Shared | `Id`, `Title`, `Category`, `Icon`, `Create`, `IsGate`, `Matches( search )` | `Create` adds the component to a GameObject. |
| `CircuitCatalog` | Shared | `All()`, `Gates()`, `Find( id )`, category consts | Everything the spawn tools can place. Ids are `gate.<name>` or `<category>.<name>` for components. |
| `CircuitWireTool` | Shared | `ToolMode`, ClassName `circuit_wire` | Pick inputs (primary, hold sprint for several), then an output (primary). Secondary cycles ports, reload clears picks or unwires. RPCs `Link`, `Unlink`. |
| `CircuitInspectTool` | Shared | `ToolMode`, ClassName `circuit_inspect` | Shows `Readout` of the aimed (or pinned) component as its status (numbers and port ids only, since status text isn't translated). Reload's hint shows only while something is pinned. |
| `CircuitPlaceTool` | Shared | `ToolMode`, `[HiddenToolMode]`, ClassName `circuit_place`; `Entry`, `Settings`, `Choices`, `Chosen`, `Offers( id )`, `Choose( id )`, `Spawn` | Shared base of the component and gate tools: places a catalogue entry; secondary copies an existing one with its settings. Hidden, and the two tools derive from it rather than from each other, because Sandbox's toolgun skips a tool when it already holds a subclass of it. |
| `CircuitSpawnTool` | Shared | `CircuitPlaceTool`, ClassName `circuit_spawn` | Any catalogue entry. |
| `CircuitGateTool` | Shared | `CircuitPlaceTool`, ClassName `circuit_gate` | Gates only. |
| `CircuitCatalogSheet` | Client | `Panel` | The searchable catalogue list in the spawn tools' settings. |
| `CircuitNotice` | Client | `NoticePanel Show( string phrase )` | A local notice with phrase text (the chip editor's file refusals); refusal keys show the red block icon. |
| `CircuitHostHooks` | Shared (set on host) | `Attach`, `Detach`, `InputChanged` (`Action<CircuitComponent>`), `OutputChanged` (`Action<CircuitComponent, CircuitPort>`), `Tick` (`Action`), `Link` (`Func<CircuitLinkRequest, CircuitHostResult>`), `Unlink` (`Func<Connection, CircuitComponent, string, string>`), `Spawn` (`Func<CircuitSpawnRequest, CircuitHostResult>`), `Limits` (`Func<CircuitComponentLimits>`), `Join` (`Action<CircuitComponent, string>`), `Leave` (`Action<CircuitComponent>`), `Send` (`Action<CircuitComponent, CircuitMessage>`), `Sound` (`Func<CircuitComponent, double, bool>`) | Null on clients. `Link`, `Unlink` and `Spawn` go through `CircuitLimits` (cap and rates) before acting; `Sound` is the per-owner sound rate. |
| `CircuitHost.Limits()` | Shared | `CircuitComponentLimits` | The host's component limits, or the defaults where there's no host hook. |
| `CircuitComponent.Owner` / `Hear` / `Refresh` / `Clean` | Shared | `Connection Owner`, `virtual void Hear( channel, slot, CircuitValue )`, `protected void Refresh()`, `protected static float Clean( value, min, max, fallback )` | Owner from Sandbox's `Ownable`; `Hear` receives channel messages; `Refresh` re-evaluates after a setting changed; `Clean` clamps a setting and rejects NaN/∞. |
| `CircuitHost.Hooks()` | Shared | `CircuitHostHooks` | Filled in by `Server/CircuitServerHost.server.csx`. |
| `CircuitLinkRequest` / `CircuitSpawnRequest` | Shared | `Caller, Source, Output, Target, Input` / `Caller, Entry, Surface, WeldTo` | Hook arguments. |
| `CircuitHostResult` | Shared | `Reason`, `Object`, `Ok`; `Refuse( reason )`, `Done( go )` | Hook result. |
| `CircuitSystem` | Host | `Attach`, `Detach`, `OutputChanged`, `InputChanged`, `Listen`, `MarkDirty`, `Flush`, `Step( float )`, `TickIfDue()`, `SendReadouts()`, `Prune()`, `ResetInput`, `State()` | See How a value flows. Tests drive `Step` directly. |
| `CircuitSystemState` | Host | `Live`, `Listeners`, `Dirty`, `Queued`, `Deferred`, `Evaluations`, `Readouts`, `Tick`, `Work` | Bookkeeping, for tests and diagnostics. |
| `CircuitPolicy.Current()` | Host | `CircuitPolicySettings` | `MaxEvaluationsPerTick` (4), `MaxWorkPerTick` (20000), `MaxWiresPerComponent` (64), `ReadoutEveryTicks` (5), `MaxComponentsPerPlayer` (1000), `SpawnsPerSecond` (10), `LinksPerSecond` (30), `Components` (a `CircuitComponentLimits`), `Reset()` (every value back to its default, the caps included). 0 or less means no limit. `CircuitPolicy.Current().MaxWiresPerComponent = 16;` |
| `CircuitComponentLimits` | Shared | `MaxAcceleration` (10000 u/s²), `MaxRange` (4096), `MinMass` (0.1), `MaxMass` (50000), `MaxHoverSpeed` (1000), `MaxCameraDistance` (4096), `SoundsPerSecond` (4, per emitter), `SoundsPerPlayerPerSecond` (20, all of one owner's emitters), `FinderScansPerSecond` (10), `Reset()` | Caps the components apply to themselves. `CircuitPolicy.Current().Components.MaxAcceleration = 2000;` |
| `CircuitLimits` | Host | `Owned( Connection )`, `CheckSpawn( Connection )`, `CheckLink( Connection )`, `CheckSound( component, now )`, `Spawn( request )`, `Link( request )`, `Unlink( caller, target, input )`, `Spawns()`, `Links()`, `Sounds()`, `Compiles()`, `Reset()` | The per-player component cap and spawn/link rates (unwiring counts as wiring; unwiring an input with no wire is refused `no_wire` before the rate), the per-owner sound rate and the chip compile rate (`Compiles()`, used by `CircuitChipUploads`); `Reset()` clears them all; checked before `CircuitSpawner`/`CircuitWiring` (which stay unlimited for host code). Counts components whose `Ownable` owner is the player. |
| `CircuitRateLimit` | Host | `bool TryUse( Guid who, double now, int perSecond )`, `Count( who )`, `Players`, `Prune( now )`, `Clear()` | A per-player sliding one-second window; refused uses aren't recorded. Players whose uses have all expired are forgotten (checked at most once a window), so departed players don't stay on record. |
| `CircuitBus` / `CircuitBusState` | Host | `Join( component, channel )`, `Leave( component )`, `Send( sender, channel, slot, value )`, `Others( channel, except )`, `State()` | Named channels for wireless components. Joining delivers each slot's latest value; leaving resets the slots the leaver last sent to their default for the rest; a sender must be on the channel. Detach leaves. |
| `CircuitMessage` | Shared | `Channel`, `Slot`, `Value` | The `Send` hook's argument (four-argument `Action`s aren't available to scripts). |
| `CircuitChannelComponent` | Shared | `CircuitComponent`; `Joined`, `Tune()`, `protected virtual string ChannelName()`, `protected Transmit( slot, value )`, `protected virtual Retuned()`, `protected static Scope( owner, shared )` | Base of components on a channel: joins `ChannelName()` on the host whenever it changes (each tick), leaves when disabled. `Scope` is the owner's id, or `*` when shared. |
| `CircuitPlacement` | Shared | `ModelPath`, `Scale`, `BoxModel()`, `HalfDepth( model )`, `Place( surface, model )`, `IsFinite( Vector3 / Rotation )` | Where a spawned box sits on a surface; the spawner and the placement ghost use the same maths. |
| `CircuitPhysics` | Shared (used on host) | `Welded( component )`, `Body( component )`, `Beam( component, length )`, `Cap( accel )`, `Range( length )`, `Push( body, accel )`, `Join( anchor, target, weld )`, `Drop( join )`, `MayTouch( component, target )`, `MayJoin( component, target )` | Shared by physics and sensor components: the prop a component is welded to, its beam out of its face, pushes capped by `MaxAcceleration` × mass, welds/no-collides held by a not-saved child. `MayTouch`: the target belongs to nobody and isn't a player, or the component's owner has access to it (latches, forcers and sockets use it). |
| `CircuitWiring.Check` / `Link` / `Unlink` | Host | `string Check( source, outputId, target, inputId )`, `CircuitHostResult Link( CircuitLinkRequest )`, `string Unlink( Connection, CircuitComponent, string )` | Link replaces any wire into the same input and delivers the current value at once. |
| `CircuitSpawner.Spawn` | Host | `CircuitHostResult Spawn( CircuitSpawnRequest )` | A disabled, removable box (`ModelPath`, `Scale`) with the component; welded to `WeldTo` (a `FixedJoint`) or frozen. The tool configures, owns and enables it. |
| `CircuitLook` | Shared | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `CircuitRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |

## Gates
Each gate is a `CircuitComponent` named `Circuit<Name>Gate`, catalogue id `gate.<name>`. Number and Bool ports are also stock signal ports with the same ids.

| Category | Gates (ports) |
|---|---|
| Arithmetic | `add`, `subtract`, `multiply`, `divide` (÷0 → 0), `modulo` (floored, ÷0 → 0), `power`, `min`, `max` (A, B → Out); `negate`, `abs`, `floor`, `ceil`, `round` (half away from zero), `sqrt` (negative → 0) (A → Out); `clamp` (Value, Min, Max → Out; Min wins when Min > Max) |
| Comparison | `equal`, `not_equal`, `less`, `less_equal`, `greater`, `greater_equal` (A, B → Bool Out) |
| Logic | `and`, `or`, `xor`, `nand`, `nor`, `xnor` (A, B → Out); `not` (A → Out) |
| Memory | `latch` (Data, Store↑, Reset → Out), `toggle` (In↑, Reset → Out), `counter` (Increment↑, Decrement↑, Reset → Count; setting Step ±1000) |
| Time | `timer` (Run, Reset → Elapsed s), `pulse` (Run → Out on for one tick every Interval s, 0.02–3600), `delay` (In → Out after Seconds, 0–60; every change replayed in order, at most 1024 waiting) |
| Selection | `if` (Condition, Then, Else → Out), `select` (Index 1–4, A–D → Out; 0 outside) |
| Trigonometry (degrees) | `sin`, `cos`, `tan`, `asin`, `acos` (input clamped to ±1), `atan` (A → Out); `atan2` (A = y, B = x → Out) |
| Vector | `vector_compose` (X, Y, Z → Vector), `vector_split`, `vector_add`, `vector_subtract`, `vector_cross`, `vector_scale` (Vector, Scale), `vector_normalize`, `vector_dot`, `vector_distance`, `vector_length` (→ Number); `angle_compose` (Pitch, Yaw, Roll), `angle_split` |
| String | `string_concat`, `string_length`, `string_upper`, `string_lower`, `string_substring` (Text, Start 1-based, Length; 0 = rest), `string_find` (1-based, 0 = none), `string_replace` (Text, Find, With), `string_equal`, `number_to_string` (setting Decimals 0–10), `string_to_number` (→ Out, Valid) |

## Components
Each component is one file under `Shared/Components/`, catalogue id `<category>.<name>`, with a `.sent`/`.prefab` pair in `Assets/entity/circuit/` for Sandbox's spawn menu (category `Circuit/<Category>`). Number/Bool ports are also stock signal ports. Host-side methods the tests drive are listed in brackets.

| Id | Class | Inputs → outputs | Settings / notes |
|---|---|---|---|
| `input.button` | `CircuitButton` (`IPressable`) | → Out | Toggle, OnValue, OffValue. Pressed with Sandbox's use key. [`Push( down )`] |
| `input.constant` | `CircuitConstant` | → Out, Text | Value, Message. |
| `input.numpad` | `CircuitNumpadInput` (`IPlayerControllable`) | → Out | Key (a Sandbox `ClientInput`), Pad 0–9, Toggle, OnValue. Pressed by the key of the seated player (or owner), or by a numpad output on the same pad of the same owner. [`PressKey( down )`] |
| `input.numpad_output` | `CircuitNumpadOutput` | On → | Pad 0–9. Presses its owner's numpad inputs on that pad over the bus. |
| `input.pod` | `CircuitPodController` (`IPlayerControllable`) | → Driving, Forward…Use (12 keys), Aim, Driver | Read from the player seated in a chair linked to its contraption. [`Drive( driver, down, aim )`] |
| `input.camera` | `CircuitCameraController` (`IPlayerControllable`, `Local.IPlayerEvents`) | Activate, Position, Angle → Viewing | Relative, Fov. The seated player (or owner) sees from it in `OnCameraPostSetup`; kept within `MaxCameraDistance`. [`See( connection )`, `View()`] |
| `display.lamp` | `CircuitLamp` (+ `PointLight`) | On, Color → | Colour, Radius 16–1024, Brightness. [`Show()`] |
| `display.indicator` | `CircuitIndicator` | A → | OffValue, OnValue, OffColor, OnColor; tints its model. [`Level`, `Current`] |
| `display.text_screen` | `CircuitTextScreen` | Text, Value → | Colour, TextSize. Text drawn on its face, cut to 1024 characters. [`Shown`] |
| `display.console_screen` | `CircuitConsoleScreen` | Text, Write↑, Clear↑ → | Lines 1–16; lines cut to 80. [`Written`] |
| `display.digital_screen` | `CircuitDigitalScreen` | X, Y, Color, Draw↑, Clear↑ → | Resolution 1–32, Width. Synced as hex (`Picture`). [`Pixel( x, y )`] |
| `display.sound_emitter` | `CircuitSoundEmitter` | Play↑↓, Volume, Pitch → | Sound (a `.sound` path; no `..` or drive), Volume, Pitch. At most `SoundsPerSecond` per emitter and `SoundsPerPlayerPerSecond` per owner (the `Sound` hook). [`Start( now )`, `Allowed( path )`] |
| `sensor.gps` | `CircuitGps` | → Position, X, Y, Z | Every tick. |
| `sensor.gyroscope` | `CircuitGyroscope` | → Angle, Pitch, Yaw, Roll | Every tick. |
| `sensor.speedometer` | `CircuitSpeedometer` | → Speed, Velocity | Relative. From movement between ticks. |
| `sensor.ranger` | `CircuitRanger` | Range → Hit, Distance, Position, Normal, Entity | Range (≤ `MaxRange`). [`Measure()`, `Reach`] |
| `sensor.target_finder` | `CircuitTargetFinder` | → Found, Target, Position, Distance, Count | Range, Players, Props; never its own contraption. Looks `FinderScansPerSecond` times a second and keeps its outputs between looks. [`Search()`, `Wants( root )`, `Due( now )`] |
| `physics.forcer` | `CircuitForcer` | Force, Length → Hit | Length. Pushes what its beam touches along the beam, if its owner has access to it (`CircuitPhysics.MayTouch`; never another player's props or another player). [`Push()`, `LastForce`, `LastTarget`] |
| `physics.vector_thruster` | `CircuitVectorThruster` | Force, Multiplier → | Relative. Multiplier counts as 1 until wired. [`Push()`, `Wanted()`, `Scale`, `LastForce`] |
| `physics.hoverball` | `CircuitHoverball` | On, ZVelocity → TargetZ, Z | Strength 1–20. Holds a height against gravity. [`Hold()`, `Target`, `LastForce`] |
| `physics.hydraulic` | `CircuitHydraulicController` | Length → Count | Sets Sandbox hydraulics/winches/muscles (`LengthConstraintEntity`) on its own and its welded prop's objects, once Length is wired. [`Targets()`, `Fraction( hydraulic, units )`] |
| `physics.weight` | `CircuitWeight` | Mass → Mass | BaseMass; within `MinMass`…`MaxMass`. [`Wanted()`] |
| `physics.latch` | `CircuitWeldLatch` | Weld, NoCollide → Welded, NoCollided, Target | Range 1–256. Joins what its beam touches, if its owner has access to it (`CircuitPhysics.MayJoin`). [`Find()`, `WeldJoint`, `FilterJoint`, `Joined()`] |
| `comms.radio` | `CircuitWirelessRadio` | A–D → OutA–OutD | Channel 1–9999, Shared. Owner's channel `radio:<owner>:<n>`, or `radio:*:<n>` when shared. Sends only changed slots. |
| `comms.plug` | `CircuitDataPlug` | A–D → OutA–OutD, Connected | [`Socket`, `Carry( from )`] |
| `comms.socket` | `CircuitDataSocket` | A–D, Eject↑ → OutA–OutD, Connected | Range 1–128, Weld. Takes the nearest free plug in range that its owner has access to (`MayTouch`); lets go on Eject or beyond twice its range. [`Nearest()`, `Connect( plug )`, `Release()`, `Plug`, `Hold`] |

Physics outputs are capped by `CircuitPolicy.Current().Components`. Components placed from Sandbox's spawn menu are owned and limited by Sandbox's own entity limits, not `CircuitLimits` (the README lists this under Known limits).

## Tool host halves
`CircuitWireTool.Link`/`Unlink` and `CircuitPlaceTool.Spawn` are public `[Rpc.Host( NetFlags.OwnerOnly )]` methods so the tests can call them on the host. Order: `FireToolAction()` (a listener may cancel) → `CanTarget` → hook (which checks `CircuitLimits`) → `SetOwner` → network spawn → `Track` → `AddUndoObject` → `FirePostToolAction()`. `CircuitWiring.CreateLink` makes the link pair disabled and un-networked so the tool sets the owner first, like Sandbox's link tool. The spawn and gate tools draw a placement ghost (`DebugOverlay.Model`, tinted `CircuitLook.Ghost( valid )`).

Wire beams stay `DebugOverlay` lines: wirebox's `wire.vpcf` uses the legacy particle system, which wirebox itself marks as broken, and addon assets can't be tested in the harness (it mounts no addon).

## Refusal reason codes
`circuit.refuse.unavailable`, `circuit.refuse.no_target`, `circuit.refuse.not_yours`, `circuit.refuse.no_port`, `circuit.refuse.no_wire`, `circuit.refuse.type_mismatch`, `circuit.refuse.too_many_wires`, `circuit.refuse.unknown_component`, `circuit.refuse.component_limit`, `circuit.refuse.too_fast`.

## Adding a component
1. A class `Circuit<Name>` deriving `CircuitComponent` (or a gate base) with `[Title( "#circuit..." ), Icon( "..." )]`.
2. Declare ports in `DefinePorts`. For each Number/Bool input add a `[SignalInput] float/bool` property whose setter calls `Receive( id, value )`; for each Number/Bool output a `[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]` (or `.Bool`) property, declared with `native: true` and returned from `NativeOutput`.
3. Compute in `Evaluate` with the readers and `Set`. Time-based components return true from `Thinks` and work in `Think( delta )`.
4. Add a catalogue entry and its phrase, a `.sent`/`.prefab` pair in `Assets/entity/circuit/` for a component, and a test.

## Expression Chip
The chip is the `CircuitChip*` files under `Shared/Chip`, `Server/Chip` and `Client/Chip`; the language and limits are in [Chip.md](Chip.md).

- **Pipeline (host only).** `CircuitChipLexer` (shared, also used by the editor's colouring) → `CircuitChipParser` / `CircuitChipExpressionParser` (precedence climbing) → `CircuitChipNode` tree → `CircuitChipCompiler` with `CircuitChipStatements` / `CircuitChipExpressions` / `CircuitChipOperators` → `CircuitChipCompiled` (closures over `CircuitChipFrame`, typed globals, event handlers, the port spec) → `CircuitChipMachine` (drives runs) over `CircuitChipRuntime` (state, quotas, budgets, holograms, timers).
- **Libraries.** `CircuitChipLibrary.Table()` builds one `CircuitChipFunctions` table from `CircuitChip<Name>Lib.Register( t )` calls (core, number, string, vector, angle, array, table, timer, entity, chat, hologram, find, sound). A function is `t.Fn( name, argCodes, returnCode, ( runtime, args ) => ..., cost )` or `t.Method( receiverCode, ...)`; type codes are `n s v a e r t` (`...` for variadic). Programs can only call what is in the table.
- **Ports.** `CircuitChipComponent.PortSpec` (`in:Name:type out:Name:type`) declares ports; `CircuitChipSystem.ApplyPorts` re-declares them on a new program, dropping only wires whose port vanished or changed kind. Number/Bool ports take the native slots `In1..In8`/`Out1..Out8`.
- **Saves and dupes.** `Source`, `Includes` and `PortSpec` are properties; on enable the host recompiles (`CircuitChipSystem.Load`). A chip enabled without passing through the tool runs with `duped()` true and doesn't start when its owner already runs `MaxChipsPerPlayer` chips.
- **Safety.** A hard ops quota per tick (all runs together) and a hard wall-clock quota per run (`TimePerRunMs`, checked every 64 ops, with headroom so GC pauses and a busy host don't halt normal chips), soft ops and CPU averages per tick with a burst debt, string/collection/timer/print/find/sound/hologram caps (new hologram models: cleaned paths, `HologramModelLoadsPerTick` per chip and `HologramModelLoadsPerPlayerPerTick` per player, counted in `CircuitChipSystemState` by Circuit tick) in `CircuitChipPolicy`. Memory: every function that copies or builds data pays ops by size before building it (`CircuitChipRuntime.SpendCells`/`SpendText`, `CircuitChipArrayLib.Store` for writes past an array's end), and `CircuitChipMemory` measures what a chip keeps between runs (globals, `$X` snapshots, `changed()` values; iterative walk; arrays and tables counted once, strings each time they are stored, since scripts can't compare string references) against `MaxChipMemoryCells`, halting it when over. The walk is timed into the tick's CPU time (so the soft time quota covers it) and runs after a run only once the ops spent since the last walk could have built as many cells as it last found, so its cost stays in proportion to paid work. Compiles (Check, Upload, Reset) are rate limited per player (`CompilesPerSecond`, in the `CircuitLimits.Compiles()` window that `CircuitLimits.Reset()` also clears, `circuit.refuse.too_fast`) and so are upload chunks and copies (`ChunksPerSecond` in `CircuitChipTool.Part` and `Copy`). Chips only hear chat from players with a pawn, and `hideChat` hides only the owner's lines unless `HideOthersChat`. Reprogramming a chip whose owner is over `MaxChipsPerPlayer` stores the program but doesn't start it. The script host allows only 128 nested script calls and that error can't be caught, so the parser, compiler and runtime budget their depth (`CircuitChipTokenStream.MaxDepth`, `CircuitChipCompiler.MaxCompileDepth`/`MaxFrames`, `CircuitChipRuntime.FrameBudget`), binary chains compile iteratively and table nesting is capped. Runs don't re-enter (a chip's own `print` reaching chat is ignored).
- **Tool host halves.** `CircuitChipTool.Part` (ordered chunks, `ChunkChars` × `MaxChunks`), `Upload`, `Check`, `Copy`, `Reset` are `[Rpc.Host( NetFlags.OwnerOnly )]` and follow the usual order; the work is in `CircuitChipHost.Hooks()` (`CircuitChipUploads`). New chips are spawned through `CircuitLimits.Spawn` under catalogue id `chip`. Refusals: `circuit.chip.refuse.errors` (with packed diagnostics), `limit`, `too_big`, `bad_upload`, plus the shared `no_target`/`not_yours`/`unavailable`.
- **Files.** `CircuitChipFiles` keeps the player's programs in `FileSystem.Data` (`circuit/chips/<path>.txt`, cleaned paths only). `CircuitChipBundle` packs a source with its includes for upload and copy.
