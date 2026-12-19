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
| `CircuitValue.Of` | Shared | `Of( double )`, `Of( bool )`, `Of( string )`, `Of( Vector3 )`, `Of( Angles )`, `Of( GameObject )` | Cleans input: NaN/∞ → 0, text cut to `MaxTextLength` (4096), invalid objects → null. |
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
| `CircuitCatalog` | Shared | `All()`, `Gates()`, `Find( id )`, category consts | Everything the spawn tools can place. Ids are `gate.<name>`. |
| `CircuitWireTool` | Shared | `ToolMode`, ClassName `circuit_wire` | Pick inputs (primary, hold sprint for several), then an output (primary). Secondary cycles ports, reload clears picks or unwires. RPCs `Link`, `Unlink`. |
| `CircuitInspectTool` | Shared | `ToolMode`, ClassName `circuit_inspect` | Shows `Readout` of the aimed (or pinned) component. |
| `CircuitSpawnTool` | Shared | `ToolMode`, ClassName `circuit_spawn`; `Entry`, `Settings`, `Choices`, `Chosen`, `Offers( id )`, `Choose( id )` | Places any catalogue entry; secondary copies an existing one with its settings. |
| `CircuitGateTool` | Shared | `CircuitSpawnTool`, ClassName `circuit_gate` | Gates only. |
| `CircuitCatalogSheet` | Client | `Panel` | The searchable catalogue list in the spawn tools' settings. |
| `CircuitHostHooks` | Shared (set on host) | `Attach`, `Detach`, `InputChanged` (`Action<CircuitComponent>`), `OutputChanged` (`Action<CircuitComponent, CircuitPort>`), `Tick` (`Action`), `Link` (`Func<CircuitLinkRequest, CircuitHostResult>`), `Unlink` (`Func<Connection, CircuitComponent, string, string>`), `Spawn` (`Func<CircuitSpawnRequest, CircuitHostResult>`) | Null on clients. |
| `CircuitHost.Hooks()` | Shared | `CircuitHostHooks` | Filled in by `Server/CircuitServerHost.server.csx`. |
| `CircuitLinkRequest` / `CircuitSpawnRequest` | Shared | `Caller, Source, Output, Target, Input` / `Caller, Entry, Surface, WeldTo` | Hook arguments. |
| `CircuitHostResult` | Shared | `Reason`, `Object`, `Ok`; `Refuse( reason )`, `Done( go )` | Hook result. |
| `CircuitSystem` | Host | `Attach`, `Detach`, `OutputChanged`, `InputChanged`, `Listen`, `MarkDirty`, `Flush`, `Step( float )`, `TickIfDue()`, `SendReadouts()`, `Prune()`, `ResetInput`, `State()` | See How a value flows. Tests drive `Step` directly. |
| `CircuitSystemState` | Host | `Live`, `Listeners`, `Dirty`, `Queued`, `Deferred`, `Evaluations`, `Readouts`, `Tick`, `Work` | Bookkeeping, for tests and diagnostics. |
| `CircuitPolicy.Current()` | Host | `CircuitPolicySettings` | `MaxEvaluationsPerTick` (4), `MaxWorkPerTick` (20000), `MaxWiresPerComponent` (64), `ReadoutEveryTicks` (5). `CircuitPolicy.Current().MaxWiresPerComponent = 16;` |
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

## Refusal reason codes
`circuit.refuse.unavailable`, `circuit.refuse.no_target`, `circuit.refuse.not_yours`, `circuit.refuse.no_port`, `circuit.refuse.no_wire`, `circuit.refuse.type_mismatch`, `circuit.refuse.too_many_wires`, `circuit.refuse.unknown_component`.

## Adding a component
1. A class `Circuit<Name>` deriving `CircuitComponent` (or a gate base) with `[Title( "#circuit..." ), Icon( "..." )]`.
2. Declare ports in `DefinePorts`. For each Number/Bool input add a `[SignalInput] float/bool` property whose setter calls `Receive( id, value )`; for each Number/Bool output a `[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]` (or `.Bool`) property, declared with `native: true` and returned from `NativeOutput`.
3. Compute in `Evaluate` with the readers and `Set`. Time-based components return true from `Thinks` and work in `Think( delta )`.
4. Add a catalogue entry and its phrase, and a test.
