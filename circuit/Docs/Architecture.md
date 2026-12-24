# Circuit API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

Paths below are relative to this guide. The addon separates [shared types and tools](../Assets/circuit/Shared/), [host systems](../Assets/circuit/Server/), [client panels](../Assets/circuit/Client/) and [tests](../Tests/).

## Host permission hook

Use `CircuitServerAdapter.CanBuild( Connection caller, GameObject target )` to check target validity, stock access and edit permission together. Door attachment checks the weld target and any distinct root. Sharing axis locks or collisions alone grants no Chip editing rights.

| Host API | Purpose |
|---|---|
| `CircuitBuildGuard.Use( CircuitBuildRule rule )` | Install the consumer's rule. An object survives a script reload. Passing `null` clears it. |
| `CircuitBuildGuard.Rule()` | Return the installed rule or `null`. |
| `CircuitBuildGuard.Allows( Connection caller, GameObject target, bool duplicate )` | Check the additional policy only. Returns true with nothing installed. Stock checks still apply. |
| `CircuitBuildGuard.Install( func )`, `Current()` | Older form, still works: a delegate that overrides the rule until passed `null`. A script reload can drop it. |

Install once from a server adapter in a game that loads both Circuit and Safeguard. Skip this example if the game already installs the [Buildkit bridge](../../play/Assets/Server/BuildkitSafeguardBridge.server.csx).

```csharp
public sealed class CircuitSafeguardRule : CircuitBuildRule
{
    public override bool Allows( Connection caller, GameObject target, bool duplicate )
    {
        var guard = SafeguardHost.For( Game.ActiveScene );
        return guard.IsValid() && guard.Active && guard.Scene == Game.ActiveScene &&
            guard.AllowsExisting( caller, target,
                duplicate ? SafeguardAction.Duplicate : SafeguardAction.Edit );
    }
}

// Once, from a server adapter
CircuitBuildGuard.Use( new CircuitSafeguardRule() );
```

Keep `Allows` read-only. An exception, a nested call to this guard or replacing the rule during a check denies that check. To compose policies, keep the previous `Rule()` and require both to pass.

For native signal resets, the host can also call `CircuitServerAdapter.InstallPassive( System.Func<Component, bool> check )`. Return true only for known passive components such as `SafeguardPropSafety` in the active scene. Missing or throwing callbacks provide no exemption. This hook does not grant edit rights. There is one slot with no getter, so a second call replaces the first and callbacks cannot be chained. A game that already installs the Buildkit bridge must add its types to that one callback. See [Other addons on the same build](#other-addons-on-the-same-build).

## How a value flows
1. A component sets an output (`Set( "Out", 3 )` inside `Evaluate`). If the value really changed, the port stores it, re-emits it on its native Sandbox `SignalOutput` when declared, and calls the `OutputChanged` hook.
2. Host: `CircuitSystem.OutputChanged` hands the value to every live wire from that output. `CircuitComponent.Accept` converts it to the input's kind and reports whether the input changed. Changed targets are queued.
3. `CircuitSystem.Flush` evaluates the queue straight away, so a chain settles in the same tick. The queue is one queue per owner (the owner recorded when the component attached), served one component per owner in turn. Each component evaluates at most `MaxEvaluationsPerTick` times per tick, each owner's components at most `MaxWorkPerOwnerPerTick` times and `MaxWorkMsPerOwnerPerTick` ms, and the whole system at most `MaxWorkPerTick` times and `MaxWorkMsPerTick` ms (the gate lane, `CircuitSystemState.Gates`, a `CircuitTickBudget` timed with `CircuitClock`; chips are left out, they have their own lanes). An owner's queue is dropped once it empties (and pooled), so departed players leave nothing behind. A component over its own or its owner's limits goes to `Deferred` and carries on next tick (re-queued from a rotating start), so a feedback loop can't hang the server; when the server's count or lane is spent the flush stops and leaves the queues as they are, so the next flush carries on with the owner whose turn was next and one owner can't starve the rest. Inside a step evaluations are charged to the lane's window; between steps (`Stepping` false: a wire made, a paste, a stock input) they stop once `OutsideMs` reaches `MaxWorkMsBetweenSteps` (8 ms, not the step's lane) and their time is carried into the next window (`ChargeOutside`, at most one full lane). The first evaluation of a step always runs, so carried time slows the queue but never stalls it. Chips queue apart (`ChipsDirty`) and are served first: their own lanes (`CircuitChipSystem.HasTime`) decide whether an input run or a load happens now, so a spent gate lane never holds a chip back. Between steps the gates stop at `MaxWorkMsBetweenSteps` (8 ms; the owner's ms cap applies inside steps only), so the chain a player's action sets off settles at once.
4. Once per fixed update, the hidden `CircuitTickRunner` (one per scene, not saved or networked, made when the first component attaches) calls `CircuitSystem.TickIfDue( catchUp )` between `CircuitTickMeter.BeginTick` and `EndTick` (a catch-up step is the engine running a second step in one frame), and `Step( delta, catchUp )`: opens the gate lane and the removal lane (`RemovalMsPerTick`, skipped on a catch-up step or while `CircuitFixedPressure.Busy()`, as are the undo-token sweeps), sweeps a slice of components (`PruneComponentsPerTick`) for dead wires, changed owners and new stock links on native outputs, drops the listeners of departed sources, re-queues deferred components, runs the thinking components (`Thinkers`, from a rotating start; idle chips leave this set while they sleep), runs the chip pass (`AfterThink`), re-sends native outputs that something is linked to (`Emitters`, so method-style stock inputs such as thrusters keep getting a signal) and every `ReadoutEveryTicks` ticks sends each watcher the readout of the component they watch, then lets `CircuitRemoval` destroy queued roots within the removal lane and `RemoveObjectsPerTick`. The sweeps (prune, departed, inert retries) work in the gate lane in batches of `CircuitSystem.SweepBatch` (16) against the step's own spend (`Spent - Carried`), so carried evaluation time never stops the clean-up; what doesn't fit carries on next step from where it stopped. `CircuitBus.Step` sends the wireless resets that leaves made due (`ResetDue`), once per slot.

Bookkeeping is kept as components come and go, so no per-player action walks the scene: `Listeners` (source → targets) and its reverse `Sources` (target → sources) make `Detach` cost the component's own wires; `Entries` records each live component's owner, wire count and chip state, kept in step with `OwnedCount`, `WiresByOwner`, `ChipsByOwner` and `RunningByOwner`. Owners are read through `CircuitOwners.KeyOf( go, fallback )`: the Ownable owner's id, or a simulated owner the tests keyed a root to (only tests write to that seam), so `OwnerOf( component )` is a `Guid` and per-owner counts work for players who left. `CircuitSystem.Rekey( component, owner )` moves a live component to another owner at once: its counts, its chip and running-chip counts, its queued evaluation and its chip's time owner. A gate queued in the old owner's queue moves at once; a chip's turn already queued for this tick's chip pass stays in the old owner's turn list, so that run is charged to the old owner's `OwnerTimePerTickMs` for this tick — accepted on purpose, because the pass walks the turn lists round by round and moving a machine mid-pass could skip or double-serve a turn, while the mischarge lasts exactly one tick (`OwnerSpent` clears and `Think` re-reads the owner every tick) and is bounded by the owner's lane (1 ms). A component given an owner shortly after it attached is re-keyed (`Recent`, at most `RecentChecksPerTick` a tick, 256); later transfers are found by the sweep. Until it is re-keyed, a pasted component whose owner is set just after it attached runs under the empty owner, so a 5000-component paste can stay live for about 20 ticks before the extras past the owner's cap turn inert; the gate time budgets bound that window.

Components that arrive past `MaxComponentsPerPlayer` or `MaxComponentsTotal` any way but the place tools (a paste, a dupe, a save, an owner given afterwards) are held in `CircuitSystemState.Inert` instead of attaching: no entry, no queue, no think, no channel, not counted (`CircuitSystem.IsInert`; a held chip's `Error` and any watcher's readout say `CircuitSystem.InertText`). `Step` retries a slice of them (`RetryInert`, 64 a tick) and attaches each once its owner and the server have room. The host keeps `CircuitComponent.WiredInputs` (synced, ",A,B,") in step with `Wires`, so clients can tell which inputs are wired (`IsWired`) for the wire tool's unwire. The wireless bus (`CircuitBus`) delivers through pooled lists and holds at most `MaxMembersPerChannel` members per channel; one more waits (`IsWaiting`) and joins when a member leaves. A leaver's sent slots are found through `HeldSlots` (component → slots), reset to their defaults in `Latest` at once and sent to the remaining members by `CircuitBus.Step` once per slot (none when nobody remains), so a 64-member channel emptying costs O(members); the wait queue is a `Queue` cleaned lazily (`WaitingFor` says where each component really waits, `WaitingCount` how many), so a radio that retuned while waiting is admitted once.

Objects another addon is removing (a root flagged `NotSaved` that isn't a `CircuitChipHologram` and holds no `Player`) or that `CircuitRemoval` holds are pending: `CircuitLimits.IsPendingRoot( go )` and `IsPendingTarget( component )`. `Spawn` (its `WeldTo`), `Link` (source or target) and `Unlink` refuse them with `circuit.refuse.no_target`, chip uploads and resets refuse a pending target, and chip finds skip them. Lamps and indicators round their look to 8 bits and send it at most `IndicatorUpdatesPerSecond` (charged to the owner's display allowance), thinking only while a change waits (`CircuitHost.Hooks().Thinking`, `CircuitSystem.SetThinking`). The sound emitter broadcasts a stop only after a start.

Sandbox interoperability depends on the `[SignalInput]` and `[SignalOutput]` members each component declares. A native setter feeds `Receive` → `InputChanged` → evaluation. Native links use Sandbox carriers. `IsWired` describes Circuit data wires, so check native setters separately, including false and zero.

## Wires
The receiving component saves one [CircuitWire](../Assets/circuit/Shared/CircuitWire.csx) per connection in `[Property] Wires`. The source component and output together with the receiving component and input identify a connection. The saved `Combine` value defaults to 0 (Single). `CircuitCombine.Valid` limits automatic inputs to Single. A shared input uses the same mode on every wire, either 1 (Any) or 2 (All) for booleans, or 3 (Sum), 4 (Min) or 5 (Max) for numbers. Removing a source recomputes the input from surviving wires. Losing the last source resets the input. Copying a supported assembly remaps the references to the copied parts.

`Route.Paint` selects one of ten colours (0–9). A cable can have up to 16 surface-relative bends, optional right-angle snapping during construction and width 0.05–0.8 (default 0.2). [CircuitWireDrawer](../Assets/circuit/Shared/CircuitWireDrawer.csx) draws temporary connections while Wire is held. [CircuitCableView](../Assets/circuit/Shared/CircuitCableView.csx) resolves the receiver's `Paths` as the anchors move and draws cables marked visible even after switching tools. A bend whose anchor is missing is skipped and the rest of the path stays. The drawer visits up to 4,096 targets and budgets 2,000 beam entries per pass. Held paths and persistent cables have separate 512-segment limits. Bends add no networked physics objects.

What used to be per wire is now per contraption: at most one `ManualLink` pair (two `circuit_link` children, one under each root) joins two roots for Sandbox's Duplicator, undo and remover — and only when the roots aren't already joined (`CircuitGrouping`, `GroupByJoints`): joints the Duplicator's walk accepts (its own joint sets, plus the `Joint` components themselves, which are there a frame before the physics sets fill), or any ManualLink pair somebody made (a stock wire's pair counts). Each end of a Circuit pair is stamped as a sentinel (`SignalSource` = its own ManualLink, empty ids), so Sandbox's wiring stamp skips it and Sandbox's destroy path finds no real wire on it; a pair is released (destroyed) only when it is still tagged `circuit_group`, still stamped, and no live wire runs between the roots — a few a step from the release queue.

Undo is per click, not per wire: the host records a click's wires on one hidden, unsaved, unnetworked `CircuitWireUndoToken` under the scene's `circuit undo` root; the tool puts that token in the player's undo once per click group (`MaxWireUndosPerPlayer` trims the oldest, wires staying). The undo runs through the one `Global.IUndoEvents` listener on the `CircuitTickRunner` — never in `OnDestroy` — and takes off the wires the token still names (undoing a batch or live edit restores the earlier connection, and a failed access check changes nothing); the budgeted sweeps clear tokens whose wires are all dead and departed players' tokens.

[Batch wiring](../Assets/circuit/Shared/CircuitBatch.csx) matches unique compatible names and types from one source to one through four distinct destinations. Each row captures its port layout and wire revision. Occupied single inputs require explicit replacement. Batch matching cannot replace combined inputs. The host validates every selected destination and the combined limit of 64 inputs before writing any connection. A stale row rejects the entire request. One undo restores previous connections unless a later edit superseded them.

## Loading and changing devices

- **Save boundary.** `CircuitComponent.CircuitFormat` is 2. [BlueprintCircuitFormat](../../blueprint/Assets/blueprint/Server/BlueprintCircuitFormat.server.csx) checks Circuit availability, version, ID, type, wires and paths before paste. An incompatible part rejects the whole mixed paste and leaves the source intact. Copied paths remap included anchors and skip omitted bends. There is no automatic upgrade of unsupported IDs or saves.
- **Wire boundary.** [CircuitWireFormat.Accepts](../Assets/circuit/Server/CircuitWireMigration.server.csx) checks the whole list before host registration. Each record requires `Format == 1` and no legacy `Link`. On direct load, [CircuitSystem](../Assets/circuit/Server/CircuitSystem.server.csx) disables an incompatible device and preserves its records for inspection.
- **Edits.** [CircuitEdit](../Assets/circuit/Server/CircuitEdit.server.csx) keeps connections for ordinary settings edits and same-mode Screen resizing. Changing the catalogue ID (even AND to OR) or switching Magnet between single and multiple pickup resets all connections after confirmation. The owned root, joints and undo identity stay in place. Confirm against the current device and connection snapshot. Stale confirmation requires another review (`circuit.refuse.confirm_change`). Reset checks access in both directions before removing incoming and outgoing Circuit wires.
- **Native retirement.** [CircuitNativeReset](../Assets/circuit/Server/CircuitNativeReset.server.csx) and [pair validation](../Assets/circuit/Server/CircuitNativeResetPairs.server.csx) require identifiable, accessible, reciprocal native carriers. Destroying the verified source carrier while both ports are live lets Sandbox retire its partner. Ambiguous, unsupported or retiring pairs block the change (`circuit.refuse.native_links`). Grouping sentinels carry no signal. Circuit never calls internal Sandbox disconnect methods.

## API reference

| Name | Side | Signature | Notes / example |
|---|---|---|---|
| `CircuitType` | Shared | `enum { Number, Bool, String, Vector, Angle, Entity, Array, Table }` | Stable values. |
| `CircuitTypes.Compatible` | Shared | `bool Compatible( CircuitType output, CircuitType input )` | Same kind, or both native (Number↔Bool). |
| `CircuitTypes.IsNative` / `Phrase` | Shared | `bool IsNative( CircuitType )`, `string Phrase( CircuitType )` | Number and Bool are native; `"#circuit.type.number"`. |
| `CircuitValue` | Shared | immutable; `Type`, `Number`, `Text`, `Vector`, `Angle`, `Entity`, `Items`, `Fields`, `IsOn` | One value on a port. |
| `CircuitValue.Of` | Shared | `Of( double )`, `Of( bool )`, `Of( string )`, `Of( Vector3 )`, `Of( Angles )`, `Of( GameObject )` | Cleans input: NaN/∞ → 0 (numbers, and each vector or angle axis), text cut to `MaxTextLength` (4096), invalid objects → null. |
| `CircuitValue.ArrayOf` / `TableOf` | Shared | `ArrayOf( IEnumerable<CircuitValue> )`, `TableOf( IEnumerable<KeyValuePair<string, CircuitValue>> )` | At most `MaxItems` (1024); nulls skipped. |
| `CircuitValue.Default` / `To` / `Same` | Shared | `Default( CircuitType )`, `CircuitValue To( CircuitType )`, `bool Same( CircuitValue )` | `To` converts Number↔Bool (non-zero is on), other mismatches give the default. `Same` compares deeply. |
| `CircuitPort` | Shared | `Id`, `Type`, `IsInput`, `Native` (bool), `Value`, `Label`, `Auto`, `static Compatible( output, input )` | One port. Ids are saved in wires and never change. `Compatible` is `CircuitTypes.Compatible` on the two kinds; the If and Select data ports are `Auto` and pair only with a port that is not. |
| `CircuitPorts` | Shared | `Input( id, type )`, `Output( id, type, native = false )`, `RemoveInput( id )`, `FindInput`, `FindOutput`, `Inputs`, `Outputs` | Declared in `DefinePorts`; lookups ignore case. Ids are not validated. Use ASCII letters and digits, unique within inputs and within outputs: the synced wire lists split on spaces, commas, `=`, `:` and `/`. |
| `CircuitComponent` | Shared | `Component` | Base of everything wireable. Override `DefinePorts`, `Evaluate`, and optionally `Thinks` + `Think( float )` and `NativeOutput( string id )`. Use `Number/Bool/Text/Vector/Angle( id )` to read and `Set( id, value )` to write. |
| `CircuitComponent.Wires` / `CircuitFormat` / `CatalogId` / `Readout` | Shared | `[Property] List<CircuitWire>`, `int`, `[Property] string`, `string` | Saved wires, save version, catalogue id, the one-line state the host last sent this machine (only a watcher gets it; not synced). |
| `CircuitComponent.WiredInputs` / `WireSources` / `WirePaints` / `WireEnds` | Shared (host sets) | `[Sync( SyncFlags.FromHost )] string` | The wired input ids (",A,B,"), each distinct live source's object id (space separated), per-wire `sourceGuidN:paint` entries when colour is in use, and every wire touching the component in both directions (`in:<input>=<sourceId>/<output>` and `out:<output>=<targetId>/<input>`, at most `CircuitWireEnds.Max` per direction — what the wire tool's markers, listing line and pane read), all kept in step by the host's `Recount`. At the wire cap (64) `WireSources` is about 2.4 KB. |
| `CircuitComponent.SendReadout` / `ShowReadout` | Shared (host sends) | `void SendReadout( Connection viewer, string text )`, `[Rpc.Broadcast( NetFlags.HostOnly )] ShowReadout( string )` | Sends a readout to one viewer (`Rpc.FilterInclude`). |
| `CircuitComponent.EmitsNative` / `NativeLinked` / `MayQuery` / `RateDue` | Shared | `virtual bool EmitsNative`, `bool NativeLinked()`, `protected bool MayQuery()`, `protected static bool RateDue( last, now, perSecond )` | Whether it has native outputs and whether any is linked; `MayQuery` counts one physics query against the owner's and server's budget (the `Query` hook); `RateDue` is the per-component rate check. |
| `CircuitComponent.Accept` | Shared (used on host) | `bool Accept( string inputId, CircuitValue value )` | Converts and stores; true when the input changed. |
| `CircuitComponent.Input` / `Output` / `WireInto` / `Describe` | Shared | `CircuitValue Input( id )`, `CircuitValue Output( id )`, `CircuitWire WireInto( inputId )`, `string Describe()` | `Describe()` is `"A = 1, B = 2 → Out = 3"`. |
| `CircuitComponent.RunEvaluate` / `RunThink` / `EmitNative` | Shared (called on host) | `void RunEvaluate()`, `void RunThink( float )`, `bool EmitNative()` | Called by `CircuitSystem`; `EmitNative` re-sends linked native outputs and says whether any was linked. |
| `CircuitWire` | Shared | `Input`, `Source`, `Output`, `Format`, `Link`, `Route`, `Combine`, `IsLive` | A live wire requires format 1, no individual link and a live source. |
| `CircuitWireRegistry` | Shared | `Register( component )`, `Forget( component )`, `GameObject Find( Guid id )`, `State()`, `Clear()` (tests) | This machine's component objects by object id, for the drawer's `WireSources` lookups. Components register in `OnEnabled` and leave in `OnDisabled`. |
| `CircuitWireDrawer` | Shared | `DrawHeld( Scene )`, `Center( GameObject )` | Bounded tool overlay with transformed mesh centres for direct links. `CircuitCableView` handles persistent visible cables. |
| `CircuitCableView` | Shared | `Snapshot( part )`, `SetRoute( part, input, snapshot, route, source )`, `SetVisibility( part, input, snapshot, visible, output, source )` (the source is optional; `output` is required when the input has several wires) | Snapshot combines part ID, `WireRevision` and `WireEnds` to detect stale edits. |
| `CircuitEdit` | Host | `string Apply( CircuitEditRequest request )` | Applies an authorized in-place edit or returns a refusal key. |
| `CircuitMenu` | Shared | `Family( id )`, `Visible( id )`, `Mode( id )` | For example, `Family( "display.graph" )` returns `display.text_screen`. |
| `CircuitView` | Shared | `const float DrawDistance` (3000), `bool Near( Vector3 )` | Whether a point is close enough to the scene's camera to draw; false without a camera (a dedicated server). (Scripts can't read `Application.IsDedicatedServer` — the name is unavailable in script modules — so the camera is the whole answer.) |
| `CircuitWatcher` | Shared | `Interval` (0.15 s), `Watching`, `bool Due( CircuitComponent shown, double now )`, `Forget()` | Wire watches one displayed component, limits changes and retries while waiting for the first readout. |
| `CircuitCatalogEntry` | Shared | `Id`, `Title`, `Category`, `Icon`, `Create`, `IsGate`, `Matches( search )`, `IsExtension`, `ModelPath`, `Settings`, `Keywords` | `Create` adds the component to a GameObject and returns null for an excluded ID. The last four describe extensions. |
| `CircuitTab` | Client | `IUtilityTab` | **Q → Circuit** lists Wire, Expression chip and Door first. Direct rows equip `circuit_spawn` for device families and `circuit_gate` for gates. All five modes use `HiddenToolMode` to stay out of the native Tools list. The settings pane follows the active toolgun mode. Reopening refreshes the pane. Searching for inspect or pin finds Wire. |
| `CircuitCatalog` | Shared | `All()`, `Gates()`, `Find( id )`, `Builtins()`, `Words( key )`, `Exclude( ids )`, `ExcludePhysicsParts( ids )` | Registry of gates, component modes, `chip` and the prop attachment. `All` and `Find` also cover extensions and skip excluded IDs. `CircuitMenu` groups the visible families. |
| `CircuitPortMarker` | Shared | `Port`, `Row`, `Column`, `Spread`, `Position`, `Wired`, `Colour` | One port marker on the aimed part: its place (set once, when the aimed part changes) and its world position (recomputed while the part moves). The wire tool owns the lists, so aiming allocates nothing. |
| `CircuitPortPick` | Shared | `Build( ports, into )`, `Place( markers, center, rotation, halfExtent )`, `Pick( markers, ray )`, `SignalColour( type )`, consts `RowLift` 9, `RowHeight` 13, `Spacing` 15, `TextSize` 16, `MinTolerance` 2.5, `ToleranceSlope` 0.05, `MinPickDistance` 20 | Older row maths used by tests. The Wire tool builds cards (`BuildCards`, then `CircuitPortCardLayout`): they face the camera, inputs left and outputs right, at most 8 rows per column, with Motion Sensor outputs in three grouped columns. A card is picked by its rectangle, and a click on the body chooses only the one eligible port. In the row maths, outputs in the lower row above the part's top face, inputs in the upper one, spread along the part's right axis around the middle; a pick is the marker nearest the aim ray within `MinTolerance` plus `ToleranceSlope` of the distance (the nearest wins when two overlap), never nearer than `MinPickDistance`. `SignalColour` is each kind's marker colour. |
| `CircuitWireEnd` / `CircuitWireEnds` | Shared | end: `Port`, `Input`, `OtherId`, `OtherPort`; `Parse( text, inputs, into )`, `Wired( text, portId )`, const `Max` 64 | Reading `CircuitComponent.WireEnds` on any machine: one end per wire touching the component, in one direction. Malformed items are skipped. |
| `CircuitWireTool` | Shared | `ToolMode` + `ICustomSettingsSheet`, ClassName `circuit_wire` | Either end can start a connection. The tool watches the aimed or pinned component through the owner-only `Watch` RPC. Batch matching uses `AddTarget`, `Rows`, `AllCurrent` and `TotalSelected`. `ManualInputFor` selects an input on a specific device. An edit keeps the original signal live until the host accepts the replacement. Disabling Wire releases its watch and clears the pin and draft. |
| `CircuitPortMarkers` | Client | `Draw( markers, names, hovered, layout )`, `Hide()`, `Close()`, `Glow`, `Dimmed` | Draws the aimed part's port cards as local world panels. |
| `CircuitWireToolSheet` | Client | `Panel` | Shows live port values, pin and follow controls, connection choices and batch matches. Each outgoing connection has its own destination and input. Edits can change either endpoint, path, colour, width and visibility. |
| `CircuitPlacer` | Shared | `Entry`, `Settings`, `District`, `GatesOnly`, `Choices`, `Chosen`, `Offers( id )`, `Choose( id )`, `ResetSettings()`, `Placement( tool )`, `Ghost( tool, select, valid )`, `Copy( tool )`, `Spawn` | Each placement mode owns a `Place` instance. Direct selection waits for the matching mode. Selecting the current family preserves its submode and settings. Secondary copies the placed part’s kind, settings and district. `CircuitPlaceHooks` bridges protected tool actions. |
| `CircuitPlaceHooks` | Shared | `FireToolAction` (`Func<ToolInput, bool>`), `CanTarget` (`Func<ToolMode.SelectionPoint, bool>`), `Apply` (`Action<Component, string>`), `SetOwner`, `Track` (`Action<GameObject>`), `Undo` (`Action<GameObject, string>`), `Post` (`Action<ToolInput>`) | The protected ToolMode members of a place tool, as delegates the tool fills in once against itself; `CircuitPlacer.Spawn` runs the action chain through them. |
| `CircuitSpawnTool` | Shared | `ToolMode`, `ICustomSettingsSheet`, ClassName `circuit_spawn`; `Entry`, `Settings`, `Choices`, `Chosen`, `Offers( id )`, `Choose( id )`, `ResetHint`, `ResetSettings()`, `Spawn`, `Place` | Component families and modes. Chip has a dedicated tool. |
| `CircuitGateTool` | Shared | `ToolMode`, `ICustomSettingsSheet`, ClassName `circuit_gate`; the same members, gates only | Gates only. |
| `CircuitCatalogSheet` | Client | `Panel` | The searchable catalogue list in the spawn tools' settings. |
| `CircuitNotice` | Client | `NoticePanel Show( string phrase )` | A local notice with phrase text (the chip editor's file refusals); refusal keys show the red block icon. |
| `CircuitHostHooks` | Shared (set on host) | `CanBuild` (`Func<Connection, GameObject, bool>`), `CanAimCamera` (`Func<Connection, CircuitFeedCamera, bool>`), `Edit` (`Func<CircuitEditRequest, string>`), `Batch` (`Func<CircuitLinkRequest, CircuitHostResult>`), `UnlinkExact` (`Func<CircuitRewireRequest, string>`), `Thinking` (`Action<CircuitComponent, bool>`), `Attach`, `Detach`, `InputChanged` (`Action<CircuitComponent>`), `OutputChanged` (`Action<CircuitComponent, CircuitPort>`), `Tick` (`Action`), `Link` (`Func<CircuitLinkRequest, CircuitHostResult>`), `Rewire` (`Func<CircuitRewireRequest, CircuitHostResult>`), `Unlink` (`Func<Connection, CircuitComponent, string, string>`), `Unwire` (`Func<Connection, CircuitComponent, string, string>`), `Spawn` (`Func<CircuitSpawnRequest, CircuitHostResult>`), `Limits` (`Func<CircuitComponentLimits>`), `Join` (`Action<CircuitComponent, string>`), `Leave` (`Action<CircuitComponent>`), `Send` (`Action<CircuitComponent, CircuitMessage>`), `Sound` (`Func<CircuitComponent, double, bool>`), `Watch` (`Action<Connection, CircuitComponent>`), `Query` (`Func<CircuitComponent, bool>`), `Display` (`Func<CircuitComponent, int, bool>`), `Press` (`Func<CircuitComponent, Connection, bool>`) | Null on clients. `Link`, `Unlink`, `Unwire` and `Spawn` go through `CircuitLimits` (cap and rates) before acting; `Sound` is the per-owner and server sound window; `Watch` is a tool asking for a readout; `Query` counts a physics query; `Display` counts screen characters; `Press` checks a player's button press. |
| `CircuitHost.Limits()` | Shared | `CircuitComponentLimits` | The host's component limits, or the defaults where there's no host hook. |
| `CircuitComponent.Owner` / `Hear` / `Refresh` / `Clean` | Shared | `Connection Owner`, `virtual void Hear( channel, slot, CircuitValue )`, `protected void Refresh()`, `protected static float Clean( value, min, max, fallback )` | Owner from Sandbox's `Ownable`; `Hear` receives channel messages; `Refresh` re-evaluates after a setting changed; `Clean` clamps a setting and rejects NaN/∞. |
| `CircuitHost.Hooks()` | Shared | `CircuitHostHooks` | Filled in by `Server/CircuitServerHost.server.csx`. |
| `CircuitLinkRequest` / `CircuitSpawnRequest` | Shared | `Caller, Source, Output, Target, Input, Group, WirePaint, Inputs, Preview, Path, Batches, Combine` / `Caller, Entry, Surface, WeldTo, TvScale` | A batch shares caller, source, group and paint. Each child supplies its destination, selected inputs and preview. `Group` is the wire tool's click group: one group's wires share an undo token. |
| `CircuitRewireRequest` | Shared | Original connection and proposed replacement | The host checks the original connection and rejects an occupied new input. Cancelling a draft leaves the original wire intact. |
| `CircuitHostResult` | Shared | `Reason`, `Object`, `New`, `Ok`; `Refuse( reason )`, `Done( go )`, `Done( go, isNew )` | Hook result. For a wire, `Object` is the click group's undo token and `New` says whether this call made it. |
| `CircuitSystem` | Host | `Attach`, `Detach`, `OutputChanged`, `InputChanged`, `Listen`, `MarkDirty`, `Flush`, `Step( float )`, `TickIfDue( catchUp, pressure )`, `Watch( viewer, target )`, `SendReadouts()`, `Prune()`, `ResetInput`, `RefreshInput`, `IsInert`, `Rekey( component, owner )`, `Recount( component )`, `OwnerOf( component )`, `OwnedBy( Guid )`, `WiresOf( Guid )`, `ChipsBy( Guid, except )`, `RunningBy( Guid, except )`, `SetRunning( chip, bool )`, `IsRunning( chip )`, `SetThinking( component, bool )`, `Query( component )`, `QueryFor( Guid )`, `CanQueryFor( Guid )`, `State()` | See How a value flows. Tests drive `Step` directly; `Prune()` sweeps everything at once. The counts are O(1) (chip counts O(that owner's chips), skipping chips whose object is being destroyed). `Query`/`QueryFor` count one physics query against this tick's budget. |
| `CircuitSystemState` | Host | `Live`, `Entries`, `Order`, `Thinkers`, `Emitters`, `Listeners`, `Sources`, `Departed`, `Queues`, `Ready`, `Queued`, `Deferred`, `Evaluations`, `WorkByOwner`, `OwnedCount`, `WiresByOwner`, `ChipsByOwner`, `RunningByOwner`, `Recent`, `Readouts`, `Watches`, `Watched`, `Physics`, `Gates`, `Removal`, `Grouping`, `GroupChecks`, `GroupQueue` / `GroupQueued`, `UndoTokens`, `GroupScratch`, `NeighbourScratch` / `NeighbourScratchB`, `ConnectedScratch`, `AfterThink`, `Chat`, `Runner`, `ChipsDirty`, `Inert`, `WorkMsByOwner`, `OutsideMs`, `Carried`, `Stepping`, `SweepCursor`, `Tick`, `Work` | Bookkeeping, for tests and diagnostics. `AfterThink` (`Action<float>`) and `Chat` (`Func<Connection, string, bool>`) are set by the chip host. The grouping lane uses a `CircuitTickBudget`. |
| `CircuitComponentEntry` | Host | `Owner`, `Wires`, `AttachedAt`, `AttachedAge`, `Chip`, `Running` | What the host recorded for a live component. |
| `CircuitComponentRing` | Host | `Count`, `At( i )`, `Contains`, `Add`, `Remove`, `Clear`, `Slice( start, count, into )` | A set that can be walked from any start without copying (O(1) add and remove). |
| `CircuitGrouping` | Host | `Tag` (`circuit_group`), `ObjectName` (`circuit_link`), `JointGrouped( a, b )`, `Ensure( a, b )`, `HasPair( a, b, except )`, `Release( a, b )`, `StepDrain()`, `Verify( component )`, `Stamp( link, partner )`, `IsStamped( link )` | See Wires. `Verify` is the sweep's hook (each check counts against `GroupChecksPerTick`); `Stamp`/`IsStamped` are the sentinel. |
| `CircuitWireUndo` / `CircuitWireUndoToken` / `CircuitWireRecord` | Host | `TokenFor( owner, group )`, `Make( scene, owner, group )`, `Undone( UndoEvent )`, `Sweep( max )`, `Trim( owner, keep )`, `PruneDeparted( scene, connected )`, `Clear()` (tests); token: `Records`, `Record( target, input, source, output )`, `RemoveWires()`, `AllDead` | See Wires. One token per click group; `CircuitSystemState.UndoTokens` is the index and the hidden `circuit undo` root. |
| `CircuitWireFormat` | Host | `Accepts( component )` | Checks the complete list before registering a loaded device. |
| `CircuitTickRunner` | Host | `Component, IChatEvent, Global.IUndoEvents`; `Ensure( Scene )` | The hidden object (`circuit_tick`, not saved or networked) that ticks the system once per fixed update, hands chat lines to the chip host once each, and hears every undo once for the wire-undo tokens. |
| `CircuitWatch` | Host | `Viewer`, `Target`, `Last` | One player's watched component and the readout last sent. |
| `CircuitPhysicsBudget` | Host | `Used`, `Refused`, `Of( owner )`, `TryUse( owner, perOwner, total )`, `Fits( owner, perOwner, total )`, `Clear()` | This tick's physics queries per owner and in all. |
| `CircuitAllowance` / `CircuitAllowanceWindow` | Host | `bool TryUse( Guid who, double now, int amount, int perSecond )`, `Used( who )`, `Players`, `Prune( now )`, `Clear()` | A per-player amount per one-second window (screen characters). An amount larger than the whole allowance fits only into an empty window. |
| `CircuitPolicy.Current()` | Host | `CircuitPolicySettings` | `MaxEvaluationsPerTick` (4), `MaxWorkPerTick` (4000; 0 evaluates nothing), `MaxWorkPerOwnerPerTick` (2000), `MaxWorkMsPerTick` (2), `MaxWorkMsBetweenSteps` (8), `MaxWorkMsPerOwnerPerTick` (1), `RemovalMsPerTick` (0.5), `RemoveObjectsPerTick` (64), `ImmediateRoots` (8), `MaxMembersPerChannel` (64), `MaxWiresPerComponent` (64), `MaxWiresPerPlayer` (2000), `ReadoutEveryTicks` (5), `MaxReadoutChars` (256), `ReadoutWatchesPerSecond` (10), `PruneComponentsPerTick` (64), `MaxComponentsPerPlayer` (1000), `MaxComponentsTotal` (0), `SpawnsPerSecond` (10), `LinksPerSecond` (30), `Components` (a `CircuitComponentLimits`), `Reset()` (every value back to its default, the caps included). `MaxNativeResetPairs` (16), `GroupMsPerTick` (0.25), `GroupChecksPerTick` (32), `GroupByJoints` (true), `MaxWireUndosPerPlayer` (256). For a cap or rate, 0 or less means no limit, with these exceptions: `MaxEvaluationsPerTick` and `MaxWorkPerTick` evaluate nothing, `MaxWiresPerComponent` blocks new wires, `MaxNativeResetPairs` refuses resets of native pairs, `ReadoutEveryTicks` sends every tick and `PruneComponentsPerTick` sweeps everything every tick. `CircuitPolicy.Current().MaxWiresPerComponent = 16;` |
| `CircuitComponentLimits` | Shared | `MaxAcceleration` (10000 u/s²), `MaxRange` (4096), `MinMass` (0.1), `MaxMass` (50000), `MaxHoverSpeed` (1000), `MaxCameraDistance` (4096), `SoundsPerSecond` (4, per emitter), `SoundsPerPlayerPerSecond` (20, all of one owner's emitters and chips), `SoundsPerSecondTotal` (200, the server), `FinderScansPerSecond` (10), `FinderMaxRange` (2048), `RangerTracesPerSecond` (20), `SocketScansPerSecond` (4), `PhysicsQueriesPerTick` (512), `PhysicsQueriesPerOwnerPerTick` (64), `ScreenUpdatesPerSecond` (8), `IndicatorUpdatesPerSecond` (10, lamps and indicators), `DisplayCharsPerPlayerPerSecond` (32768), `MaxPressDistance` (200), `PressesPerSecond` (10), `AllowHiddenPlayers` (false), `AllowHiddenProps` (false), `Reset()` | Caps the components apply to themselves. `CircuitPolicy.Current().Components.MaxAcceleration = 2000;` |
| `CircuitLimits` | Host | `Everyone`, `Owned( Connection )`, `Wires( Connection )`, `CheckSpawn( Connection )`, `CheckEdit( Connection )` (shares the spawn window), `CheckLink( Connection )`, `IsPendingRoot( go )`, `IsPendingTarget( component )`, `CheckSound( component, now )`, `CheckPress( button, caller, now )`, `CheckDisplay( screen, chars, now )`, `Watch( viewer, target )`, `Spawn( request )`, `Link( request )`, `Unlink( caller, target, input )`, `Unwire( caller, source, output )`, `HasLiveOutgoing( source, output )`, `Spawns()`, `Links()`, `Sounds()`, `SoundsTotal()`, `Compiles()`, `Watches()`, `Presses()`, `Display()`, `Reset()` | The per-player component cap, the server cap (`MaxComponentsTotal`), the per-player wire cap (`wire_limit`, only for a new wire, not a replacement), spawn/link rates (unwiring counts as wiring — unwiring a port with no wires is refused `no_wire` before the rate, and an output unwires for one rate use however many inputs it fed; its targets come from CircuitSystem's listener map); the per-owner and server sound windows (a sound refused for its owner doesn't use the server's), the chip compile rate (`Compiles()`, also used by scripted `reset()`), the watch rate, button presses (rate, then the caller's pawn within reach) and screen characters; `Reset()` clears them all; checked before `CircuitSpawner.Spawn` and `CircuitWiring.Link`/`Unlink` (which stay unlimited for host code); `Batch`, `Rewire` and `UnlinkExact` check the rates themselves. The wire cap applies to a new wire or an added combined source, and checks both the caller and the target's owner. |
| `CircuitRateLimit` | Host | `bool TryUse( Guid who, double now, int perSecond )`, `bool Fits( who, now, perSecond )`, `Count( who )`, `Players`, `Prune( now )`, `Clear()` | A per-player sliding one-second window; refused uses aren't recorded, and `Fits` peeks without recording. Players whose uses have all expired are forgotten (checked at most once a window), so departed players don't stay on record. |
| `CircuitBus` / `CircuitBusState` | Host | `Join( component, channel )`, `Leave( component )`, `Step()`, `IsWaiting( component )`, `ReleaseRadio`, `Send( sender, channel, slot, value )`, `Others( channel, except )`, `State()` | Named channels for wireless components. Joining delivers each slot's latest value; leaving resets the slots the leaver last sent to their default for the rest; a sender must be on the channel, and a radio cannot take a slot another sender holds. Detach leaves. |
| `CircuitMessage` | Shared | `Channel`, `Slot`, `Value` | The `Send` hook's argument (four-argument `Action`s aren't available to scripts). |
| `CircuitChannelComponent` | Shared | `CircuitComponent`; `Joined`, `Tune()`, `protected virtual string ChannelName()`, `protected Transmit( slot, value )`, `protected virtual Retuned()`, `protected static Scope( owner, shared )` | Base of components on a channel: joins `ChannelName()` on the host whenever it changes (each tick), leaves when disabled. `Scope` is the owner's id, or `*` when shared. |
| `CircuitPlacement` | Shared | `Face( point, eye )`, `IsFinite( Vector3 / Rotation )` | Checks placement coordinates. Floor and ceiling placement use the player’s right axis to orient lettering. `CircuitLooks.Place` fits the model to the surface. |
| `CircuitLookFace` | Shared | `enum { None, Text, Console, Digital }` | Whether a look has a lit face, and which kind. |
| `CircuitLookEntry` | Shared | `Id`, `ModelPath`, `Size` (width across, depth out, height up), `Tint`, `Name`, `NameSize`, `Face`, `FaceColor`, `Model()` | One entry's look. |
| `CircuitLooks` | Shared | `Metadata( id )`, `Find( id, district )`, `Model( path )`, `Place( surface, look )`, `GhostTint( look, valid )` | Metadata supplies labels without loading a model. `Find` resolves the requested district, defaulting to Industrial. Placement needs a valid mounted body. Fading Door uses its target’s existing renderer. |
| `CircuitLookPanels` | Client | `Ensure( Scene )`, `Refresh()`, `TextFor( go )`, `ShownCount`, `MaxPanels` (48), `Distance` (500), `RefreshPerFrame` (128) | A local pool fits instrument readings and screen text to the mounted model. Initial activation waits one refresh for the housing. Gates and chips carry their markings on the model. Pixels and Video have separate renderers. No panel is networked or saved. |
| `CircuitPhysics` | Shared (used on host) | `Welded( component )`, `Body( component )`, `Beam( component, length )`, `Cap( accel )`, `Range( length )`, `Push( body, accel )`, `Join( anchor, target, weld )`, `Drop( join )`, `MayTouch( component, target )`, `MayJoin( component, target )` | Shared by physics and sensor components: the prop a component is welded to, its beam out of its face, pushes capped by `MaxAcceleration` × mass, welds/no-collides held by a not-saved child. `MayTouch`: the target belongs to nobody and isn't a player, or the component's owner has access to it (latches, forcers and sockets use it). |
| `CircuitWiring.Check` / `Link` / `Unlink` | Host | `string Check( source, outputId, target, inputId )`, `CircuitHostResult Link( CircuitLinkRequest )`, `string Unlink( Connection, CircuitComponent, string )`, `Batch`, `Rewire`, `UnlinkExact` | Single replaces an ordinary single wire. An explicit combine mode can add a source. Reject duplicate endpoints, conflicting modes and ambiguous removals. |
| `CircuitSpawner.Spawn` | Host | `CircuitHostResult Spawn( CircuitSpawnRequest )` | For ordinary spawns the host returns a disabled part welded to `WeldTo` or frozen. For `control.fading_door`, `WeldTo` identifies the target prop and the result contains only a detach token. |
| `CircuitLook` | Shared | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `CircuitRemoval` | Host | `Take`, `EnqueueBulk( roots, owner )`, `Step`, `IsPending( root )`, `Flush`, `Forget`, `Queue()`, `Clear()` | Budgeted destruction of Circuit roots. See [Bulk cleanup](#bulk-cleanup). |
| `CircuitRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |

## Gates
The Circuit tab lists 67 `gate.<name>` entries by category. Each gate derives from `CircuitComponent`. Native interoperability follows the signal members on that gate.

AND, OR, NAND, NOR, Add, Multiply, Min and Max start with A and B. As inputs are used they expose a spare through H. A connected zero or false counts. Disconnecting a used slot retains it until explicitly removed. Spare slots do not participate.

[If and Select](../Assets/circuit/Shared/Gates/CircuitSelector.csx) bind their data ports to a common type inferred from a producer or consumer. Conflicting types are refused. Removing the last binding releases the type when no native data connection remains.

| Category | Gates (ports) |
|---|---|
| Arithmetic | `add`, `subtract`, `multiply`, `divide` (÷0 → 0), `modulo` (floored, ÷0 → 0), `power`, `min`, `max` (A, B → Out); `negate`, `abs`, `floor`, `ceil`, `round` (half away from zero), `sqrt` (negative → 0) (A → Out); `clamp` (Value, Min, Max → Out; Min wins when Min > Max) |
| Comparison | `equal`, `not_equal`, `less`, `less_equal`, `greater`, `greater_equal` (A, B → Bool Out) |
| Logic | `and`, `or`, `xor`, `nand`, `nor`, `xnor` (A, B → Out); `not` (A → Out), `player_filter` (Player, AllowList, BlockList → Allowed, Blocked), `voice_command` (Enable, Phrase, Mic → Matched; see [Voice integration](#voice-integration)) |
| Memory | `latch` (Data, Store↑, Reset → Out), `toggle` (In↑, Reset → Out), `counter` (Increment↑, Decrement↑, Reset → Count; setting Step ±1000) |
| Time | `timer` (Run, Reset → Elapsed s), `pulse` (Run → Out on for one tick every Interval s, 0.02–3600, at least one low tick between pulses), `delay` (In → Out after Seconds, 0–60; ordered queue of 1024, oldest dropped on overflow) |
| Selection | `if` (Condition, Then, Else → Out), `select` (Index 1–4, A–D → Out; type default outside range) |
| Trigonometry (degrees) | `sin`, `cos`, `tan`, `asin`, `acos` (input clamped to ±1), `atan` (A → Out); `atan2` (A = y, B = x → Out) |
| Vector | `vector_compose` (X, Y, Z → Vector), `vector_split`, `vector_add`, `vector_subtract`, `vector_cross`, `vector_scale` (Vector, Scale), `vector_normalize`, `vector_dot`, `vector_distance`, `vector_length` (→ Number); `angle_compose` (Pitch, Yaw, Roll), `angle_split` |
| String | `string_concat`, `string_length`, `string_upper`, `string_lower`, `string_substring` (Text, Start 1-based, Length; 0 = rest), `string_find` (1-based, 0 = none), `string_replace` (Text, Find, With), `string_equal`, `number_to_string` (setting Decimals 0–10), `string_to_number` (→ Out, Valid) |

The Delay gate records a deadline for each input change using the current Seconds setting. Editing Seconds preserves the queue and all connections. A shorter delay cannot move a later value ahead of an earlier one. At capacity, each new change replaces the oldest pending change.

## Script reloads

A script reload keeps objects and their methods and can drop any stored delegate. Circuit's own hooks are objects for that reason. Where a delegate form remains, losing it refuses the action.

`CircuitDoorAccess.Hooks().Host` (`CircuitDoorAccessApi`: `Submit`, `Tick`, `Forget`) and `CircuitDoorInstall.Hooks().Host` (`CircuitDoorInstallApi`: `Apply`, `EditFade`) can be wrapped: derive from the class, keep the previous object, override every method and forward to it, then assign your object to `Host`. Assign once: check `Host is YourClass` first. `Submit` and `Apply` can still be read and assigned as delegates; a reload can lose an assigned wrapper, and Circuit then refuses until one is assigned again. It never runs the unwrapped action in its place.

The other object forms are `CircuitServerAdapter.UsePassive( CircuitPassiveRule )` and `CircuitKeypadAccess.Use( CircuitKeypadGrant )`.

## Circuit component extensions v1

Circuit is a **compile dependency** of the consumer. Mount Circuit and the consumer's trusted scripts and model on the host and every client before compiling the consumer. A missing `CircuitExtensions`, `CircuitComponent` or draft type can prevent compilation before any version check runs. Keep an optional integration in its own script set and only load it when its dependencies are present.

Register with `CircuitExtensions.RegisterPart`. Put the call in the consumer's shared startup script, for example `Assets/example/Shared/ExampleBootstrap.csx`. A `.server.csx` installer alone would leave client menus empty. Registration is local and sends no code or assets. Use the same ID, component, ports and model on each peer.

Make startup safe to repeat. The local bootstrap probe recorded `calls=3` across three Play sessions. Check that the registry still holds your exact entry on each invocation. Counting startup calls cannot tell you how many entries are registered.

```csharp
// The consumer defines ExampleRelay as a sealed CircuitComponent subclass.
if ( !ExampleBootstrap.Install() ) Log.Warning( "Example relay registration failed" );

public sealed class ExampleRelayPart : CircuitExtensionPart
{
    public override CircuitComponent Create( GameObject root ) => root.AddComponent<ExampleRelay>();
    public override bool MatchesRestored( CircuitComponent part ) => part is ExampleRelay;
}

public sealed class ExampleBootstrap
{
    const string Id = "example.relay";
    static readonly ExampleBootstrap owner = new();
    CircuitCatalogEntry handle;

    public static bool Install()
    {
        if ( owner.handle is not null && CircuitExtensions.Find( Id ) == owner.handle ) return true;
        if ( !CircuitExtensions.RegisterPart( 1, Id, "Relay", "Switches", "toggle_on",
            "example/models/relay.vmdl", new ExampleRelayPart(), "switch contact" ) ) return false;
        owner.handle = CircuitExtensions.Find( Id );
        return owner.handle is not null;
    }

    public static void Retire()
    {
        if ( owner.handle is not null ) CircuitExtensions.Unregister( owner.handle );
        owner.handle = null;
    }
}
```

### Nameplates

A name tag is only ever drawn inside a nameplate modelled into the part. An extension component without one shows no tag. To have one, model a flat recess and override two properties on the component:

```csharp
public override Vector3 NameplateCentre => new( 2.5f, 0f, -1f ); // x: recess floor, y: across, z: up
public override Vector2 NameplateSize => new( 3.2f, 1f ); // clear width and height
public override float NameplatePitch => 40f; // optional: degrees the recess leans back to face up
```

All are in the space of the root renderer's model. A plate that reaches outside that model's bounds is ignored. Long names shrink to fit the width.

Call `ExampleBootstrap.Retire()` from the consumer's own teardown before replacing its scripts. This is an explicit method, with no automatic unload callback. If another registration already owns the ID, leave it intact. After a registry rebuild, call the installer again when both script sets are ready. Never register from a placement callback or from every spawned component. `Create` must return a new component attached to the supplied root. Keep unrelated side effects out of `Create`.

The [host bootstrap](../Assets/circuit/Server/CircuitServerHost.server.csx) demonstrates top-level statements. The [integration consumer](../../integration/Tests/BuildkitExtensionTests.csx) exercises registration, an optional settings draft, placement, wiring, undo and retirement after loading. These checks do not establish automatic ordering between separately distributed addons. Verify that `CircuitCatalog.Find( "example.relay" )` returns the expected entry on each peer before using the tool.

`CircuitExtensions.RegisterPart( version, id, title, category, icon, modelPath, part, keywords )` takes a `CircuitExtensionPart`. Override `Create`; for settings override `HasSettings` and `Settings`, for an own-object body `HasBody` and `Body`, and for restore `MatchesRestored`. The registration keeps working after a script reload.

[CircuitExtensions](../Assets/circuit/Shared/CircuitExtensions.csx) exposes `Version = 1`. Pass the version your addon implements. `RegisterPart` returns false on unsupported versions, invalid metadata, a missing part and duplicate, reserved or excluded IDs. Registration validates the path syntax only. Placement still requires the real model, normal host authorization, collision checks and limits.

The older `Register` with callbacks still works, with the same rules, but a script reload can leave its parts broken until the next scene. Its optional arguments, in order, are `System.Func<object> settings`, `string keywords` and `System.Func<CircuitComponent, bool> matchesRestored`.
- IDs are at most 64 characters. Use two or more dot-separated segments, each beginning with a lowercase ASCII letter and continuing with lowercase letters, digits or underscores. The namespaces `circuit`, `gate`, `input`, `display`, `sensor`, `physics`, `comms`, `control` and `chip` are reserved. V1 adds components only.
- Supply a plain English title (1–64 characters), category (1–48) and optional search keywords (up to 160). Use printable ASCII. Omit leading and trailing spaces, a leading `#`, and any `<` or `>` characters.
- Use a Material icon identifier of 1–64 lowercase ASCII letters, digits or underscores.
- Supply a relative model path of at most 240 characters including `.vmdl`. Include at least one directory and separate segments with `/`. Each directory name and the filename without its extension must contain 1–64 lowercase ASCII letters, digits, underscores or hyphens.
- `CircuitCatalog.Find(id)` resolves a built-in or extension. `CircuitCatalog.All()` returns a read-only snapshot in built-in then registration order. Refresh cached menus when `CircuitExtensions.Revision()` changes. `CircuitCatalog.Builtins()` preserves all definitions. `CircuitCatalog.Gates()` lists allowed gates only.
- On successful registration keep the exact entry returned by `CircuitExtensions.Find(id)`. Pass it to `CircuitExtensions.Unregister(entry)` on unload. Stale handles cannot remove newer entries. Unregistering affects future lookups and leaves existing objects alone. Keep the addon installed when loading builds that use it.

### Extension components and ports

A sealed `CircuitComponent` subclass is the whole contract. Declare ports in `protected override void DefinePorts( CircuitPorts ports )`, compute in `protected override void Evaluate()` with `Number/Bool/Text/Vector/Angle( id )` and `Set( id, value )`, and use `Thinks` with `Think( float )` for time. For stock Sandbox signals follow step 2 of [Adding a component](#adding-a-component). Mark each player setting `[Property, ClientEditable]`.

Port values exist on the host only: `Input( id )` and `Output( id )` on a guest do not follow the host (a chip output reads 0 there). A guest sees live values through the Wire readout, sent to whoever is watching (`SendReadout`), and through stock Sandbox signal outputs. Client code that needs a value must have the host sync it, as `FieldText` and `GuideReach` do.

On placement the factory must add its component to the supplied root and leave the component enabled and the root disabled. The root must end up with exactly one `CircuitComponent`. The host sets `CatalogId`. A factory that breaks these rules or throws is refused with `circuit.refuse.unknown_component`.

### Extension settings

`Settings()` must return a new object deriving [CircuitPartSettings](../Assets/circuit/Client/CircuitPartSettings.csx). Anything else is ignored and the part has no settings pane. Each draft property reads and writes one JSON key through `Values`, and the key must match a `[Property, ClientEditable]` name on the component. Mark every draft property `[Property]`: the pane draws nothing for one without it.

```csharp
public sealed class ExampleRelayDraft : CircuitPartSettings
{
    [Property]
    public float Offset
    {
        get => Values.Read( "Offset" ) is { } value ? Json.FromNode<float>( value ) : 2f;
        set => Values.Write( "Offset", Json.ToNode( value ) );
    }
}
```

In the part, override `HasSettings()` to return true and `Settings()` to return `new ExampleRelayDraft()`. The pane shows the first property and puts the others under Advanced. `ExampleRelay` in this case declares `[Property, ClientEditable] public float Offset { get; set; } = 2f;`.

### Extension bodies

An extension that is more than one model, such as a turret with moving parts, overrides `HasBody()` to return true and supplies the object from `Body()`. It returns a new, disabled root (for a prefab, `GameObject.Clone` with `StartEnabled = false`) that the component factory accepts. Circuit stands it on the surface (`BodyPose`: up is the surface normal), tags it `removable`, adds the component, then welds it to the prop or freezes its `Rigidbody` on the world. It adds no renderer, collider or field model of its own. Give the root a `ModelRenderer` using the registered model path, or edits are refused with `circuit.refuse.model_missing`.

### Limits of v1 extensions

- One authored model. No district variants, and placement identity draws no port preview.
- Wire's live Configure shows the same draft as placement. It accepts booleans, finite numbers and strings up to 256 characters (`CircuitExtensions.AcceptsLive`); the component's `ClientEditable` properties decide what is applied.
- Edit cannot change a device to or from an extension ID (`circuit.edit.same_extension`).
- Blueprint refuses a paste that contains an extension component. [BlueprintCircuitFormat](../../blueprint/Assets/blueprint/Server/BlueprintCircuitFormat.server.csx) accepts only built-in IDs and class names.
- The Seat Controller's native light restore is skipped while an extension component is in the scene.

### Without a compile dependency

An addon that must load without Circuit, such as Sign or Surface, cannot name any `Circuit*` type. That rules out `CircuitExtensions`, `CircuitPorts`, `CircuitType` and `CircuitValue`. Its only signal contract is Sandbox's own: `[SignalInput]` and `[SignalOutput]` members carrying Number or Bool. Circuit's native outputs can drive such an input through Sandbox signal wiring, and a stock output can drive any input. Circuit's Wire tool links `CircuitComponent` to `CircuitComponent` only, and String, Vector, Angle, Entity, Array and Table values do not leave Circuit this way.

### Other addons on the same build

Circuit treats a component it does not recognise as a possible signal source.

- Changing a device's catalog ID or the magnet mode inspects every component on its connected build. One that isn't in [CircuitPassiveParts](../Assets/circuit/Server/CircuitPassiveParts.server.csx), for example on a prop the device is welded to, refuses the change with `circuit.refuse.native_links`. The game can exempt it with `CircuitServerAdapter.InstallPassive`.
- The Seat Controller's native light restore checks the whole scene against a fixed list in [CircuitPassiveParts](../Assets/circuit/Server/CircuitPassiveParts.server.csx): every component of the engine and Sandbox without a signal output, and Buildkit's own. `InstallPassive` does not apply, so an unrecognised component anywhere skips the restore.

### Bulk cleanup

Use `CircuitRemoval.EnqueueBulk(roots, owner)` only for authorized, independent roots that can stay active until their turn. The queue reserves them as pending. The fixed removal driver processes them under the existing removal budget. Keep the driver running and check `CircuitRemoval.IsPending(root)` before allowing another operation on a reserved root.

Use `CircuitRemoval.Take` for player undo and rollback. Those roots must become inert immediately, even when destruction spans several steps.

### Game-specific catalog restrictions

Install the same exact, case-sensitive IDs at shared script startup on the host and every client, before restoring a scene. The default catalog has no exclusions. For example, a game can keep the Forcer and Weld Latch while removing six other physics parts and the Chip.

```csharp
CircuitCatalog.ExcludePhysicsParts( new[] {
    "physics.vector_thruster", "physics.hoverball", "physics.hydraulic",
    "physics.servo", "physics.magnet", "physics.weight"
} );
CircuitGameItems.Exclude( new[] { "chip" } );
```

`CircuitCatalog.ExcludePhysicsParts` validates the entire array against the built-in Physics category before adding anything. `CircuitCatalog.Exclude` forwards to `CircuitGameItems.Exclude` for any catalog ID, including gates, individual display modes, `control.fading_door` and extensions. Exclusions accumulate for the script lifetime. Use `CircuitGameItems.Restrict(ids)` for a temporary scope and call the returned action in `finally`. It releases only that scope.

The menu rebuilds on revision changes. Allowed modes remain selectable when their default row is hidden. Host placement, cached factories and edits reject excluded choices. The host disables excluded components on activation, including pasted parts and older physics devices missing a catalog ID. It retains the root and saved settings. Installing restrictions after startup does not sweep already running devices. Removing a temporary restriction does not automatically re-enable disabled components.

### Editing restored extension components

A fresh host placement records the registration that created the component. A save retains the catalog ID but cannot carry that in-memory registration handle into another session. For restored instances, `matchesRestored` is the addon's explicit statement that its current settings are compatible with the existing component. The example checks a sealed type. If that type has had incompatible settings layouts, also check a persisted schema version. Matching a type, ID or model alone cannot establish which factory originally created a saved object.

The host captures the installed entry on first initialization of an unbound restored component and checks compatibility once. The predicate should only inspect the supplied instance. The host rechecks the registration after the callback. A missing entry or predicate, a false result, an exception or a changed registration leaves the instance ineligible for extension edits. Re-enabling the component or registering another factory under the same ID cannot grant editing rights to that instance.

Compatibility is separate from caller authorization. A rejected edit must leave the component, settings and wires intact. An unauthorized edit cannot trigger a compatibility callback or a factory replay. This contract covers editing an instance the engine has restored successfully. It cannot recover missing scripts or assets, restore historical identity or add Blueprint format support.

## Components

[CircuitCatalog](../Assets/circuit/Shared/CircuitCatalog.csx) registers concrete IDs. [CircuitMenu](../Assets/circuit/Shared/CircuitMenu.csx) groups them into **25 visible device families**. Each device or gate row selects its own entry. Door handles both installed hardware and Fading Door. [CircuitTabTests](../Tests/CircuitTabTests.csx) checks the action rows and search separately from the underlying tool registrations.

| Menu group | Component families |
|---|---|
| Controls | Button, Constant, Numpad, Seat Controller (`input.pod`), Keypad |
| Media | Camera, Screen, Light, Speaker |
| Sensors | Motion Sensor, Range Sensor, Target Finder |
| Physics | Force Beam, Vector Thruster, Hoverball, Hydraulic Controller, Adjustable Weight, Weld Latch, Servo, Magnet |
| Connections | Radio, Data Connector |

Numpad groups Listen and Send. Data Connector groups Plug and Socket. Motion Sensor groups position, rotation and speed. Light includes `display.indicator`. The Screen labels are Text, Console, Pixels, Video, Gauge, Progress Bar and Graph. Pixels uses `display.digital_screen` and Video uses `display.monitor`. Use concrete IDs for ports and saves.

`CircuitSpawnTool.TvScale` passes through `CircuitPlacer.TvScale` to `CircuitSpawnRequest.TvScale`. [CircuitTvSize](../Assets/circuit/Shared/CircuitTvSize.csx) scales all seven Screen modes proportionally in preview and placement. `Clamp` accepts 0.5–2× and maps nonfinite input to 1×. `ClampExisting` can read existing transforms up to 3×. Other families use 1×.

### Camera and Video

`display.camera` emits a Camera Entity for a Video Screen, directly or via an Entity selector. An unwired Position or Angle follows the corresponding part of the physical lens pose. The host bounds the position by `MaxCameraDistance` and sends changed poses to the camera owner. Camera Off stops broadcasting and clears the output. Screen Off clears only that screen’s binding. `CircuitMonitor` rechecks ownership and source activity even when the input reference stays unchanged. Watching a Video Screen leaves the player camera alone. Initial Camera placement opens a separate aiming view for the placer.

[CircuitMonitorView](../Assets/circuit/Client/CircuitMonitorView.csx) renders locally. It excludes first-person models and monitor surfaces from the feed. At most two feeds share one capture per update. One nearby primary can use 768 × 432 at up to 24 Hz. Secondary or distant feeds use 320 × 180 at up to 10 Hz. These are scheduling limits, independent of physical screen size.

[CircuitFeedViewer](../Assets/circuit/Client/CircuitFeedViewer.csx) publishes four optional client delegates in `Game.Scripting.Globals` under `buildkit.feeds.v1.`. Call `count()` to refresh the local list, then `caption(page, slot)` and `picture(viewer, page, slot)` with zero-based pages and slots. Each page holds two cameras. Both lookups recheck local ownership. A missing picture returns null. Call `close(viewer)` when the viewer closes to release its capture slots. A script reload ends a delegate, so cameras publish them again every frame and stamp `at` with `RealTime.Now`: read them each time and don't call them when the stamp is over half a second old.

### Speaker

`CircuitSounds` maps ten named choices to sound events. The draft and saved `Sound` value hold a path, so a previously saved custom path can survive without a matching menu index. The picker auditions a named choice locally for up to three seconds. Live playback requires a mounted, allowed event and the host’s rate and loop checks. Changing an active sound stops the old event before attempting the new one. A missing replacement cannot leave the old event playing.

### Bodies and mounting

[CircuitField](../Assets/circuit/Shared/CircuitField.csx) maps registered IDs to [field models](../Assets/circuit/field/) with local +X facing out. Gates share `gate.vmdl` with operation groups. Screen modes share `monitor.vmdl`, Camera uses `cctv.vmdl`, both Numpad modes use `numpad.vmdl` and Chip uses `chip.vmdl`. Button and Keypad fit the casting separately from conduits that cross the mounting plane.

[CircuitDistrict](../Assets/circuit/Shared/CircuitDistrict.csx) maps 0 Industrial to the base filename and 1 Residential, 2 Commercial and 3 Underground to the suffixes `_residential`, `_commercial` and `_underground` before `.vmdl`. A placement request carries a district ID. The host resolves the model from the catalogue and rejects invalid or unavailable choices. Appearance is separate from port identity. Placed edits derive the district from the existing renderer. Door hardware records one district for the entire fitting. The host determines the snap pose from the leaf. Fading Door retains the original barrier.

### Device contracts

The table lists concrete IDs and [component classes](../Assets/circuit/Shared/Components/). Brackets name host methods or properties used by tests. Keep existing [prefab paths](../Assets/entity/circuit/) stable. Their presence does not authorize loading an unsupported format.

| Id | Class | Inputs → outputs | Settings / notes |
|---|---|---|---|
| `input.button` | `CircuitButton` (`IPressable`) | → Out | Toggle, OnValue, OffValue. Pressed with Sandbox's use key. [`Push( down )`] |
| `input.constant` | `CircuitConstant` | → Out, Text | Value, Message. |
| `input.numpad` | `CircuitNumpadInput` (`IPlayerControllable`) | → Out | Key (a Sandbox `ClientInput`), Pad 0–9, Toggle, OnValue. Pressed by the key of the seated player (or owner), or by a numpad output on the same pad of the same owner. [`PressKey( down )`] |
| `input.numpad_output` | `CircuitNumpadOutput` | On → | Pad 0–9. Presses its owner's numpad inputs on that pad over the bus. |
| `input.pod` | `CircuitPodController` (`IPlayerControllable`) | → Driving, Forward…Use (12 keys), Aim, Driver | Seat Controller reads from the player seated in a chair linked to its contraption. [`Drive( driver, down, aim )`] |
| `display.camera` | `CircuitFeedCamera` | Position, Angle, Off → Camera | Relative, Fov. The owner receives the bounded pose for Video Screens. Off stops the feed. |
| `input.keypad` | `CircuitKeypad` | → Grant, Deny | Use submits an access attempt. |
| `input.microphone` | `CircuitMicrophone` | Record, Listen, Stop, Clear → Source, Recording, Listening, Ready, Command, Matched | Commands. Needs the game's audio adapter. See [Voice integration](#voice-integration). |
| `control.fading_door` | `CircuitFadingDoor` | Open, Close → IsOpen | Prop attachment. Close takes priority. |
| `display.lamp` | `CircuitLamp` | On, Level, Color → | On alone switches the lens. Level drives the gradient even at zero. Wired Color overrides it, including black. On can switch room light independently. Cast Light off suppresses room lighting. |
| `display.indicator` | `CircuitIndicator` | A → | OffValue, OnValue, OffColor, OnColor; tints its model. [`Level`, `Current`] |
| `display.text_screen` | `CircuitTextScreen` | Text, Value → | Colour, TextSize. Text drawn on its face, cut to 1024 characters. [`Shown`] |
| `display.console_screen` | `CircuitConsoleScreen` | Text, Write↑, Clear↑ → | Lines 1–16; lines cut to 80. [`Written`] |
| `display.digital_screen` | `CircuitDigitalScreen` | X, Y, Color, Draw↑, Clear↑ → | Resolution 1–32, Width. Synced as base64 RGB triples (`Picture`). Clients recover the row width from the frame. [`Pixel( x, y )`] |
| `display.monitor` | `CircuitMonitor` | Camera, Off → | Displays an authorized camera feed locally. |
| `display.gauge`, `display.progress`, `display.graph` | `CircuitMeterScreen` | Value → | Minimum, Maximum, Units. Graph retains 24 samples. |
| `display.sound_emitter` | `CircuitSoundEmitter` | Play↑↓, Volume, Pitch → | Sound, Volume, Pitch, Loop. `Allowed( path )` checks the `.sound` path. `Start( now )` checks availability and playback budgets. Wired Volume (0–1) and Pitch (0.5–2) override settings. |
| `sensor.gps` | `CircuitGps` | → Position, X, Y, Z, Angle, Pitch, Yaw, Roll, Speed, Velocity | Motion Sensor. `ReadoutMode` selects the face. `Relative` controls the velocity frame. |
| `sensor.gyroscope` | `CircuitGyroscope` | → Angle, Pitch, Yaw, Roll | Every tick. |
| `sensor.speedometer` | `CircuitSpeedometer` | → Speed, Velocity | Relative. From movement between ticks. |
| `sensor.ranger` | `CircuitRanger` | Range → Hit, Distance, Position, Normal, Entity | Range (≤ `MaxRange`). [`Measure()`, `Reach`] |
| `sensor.target_finder` | `CircuitTargetFinder` | → Found, Target, Position, Distance, Count | Excludes its own contraption. ThroughWalls requires the corresponding `AllowHiddenPlayers` or `AllowHiddenProps` policy. Looks `FinderScansPerSecond` times a second and keeps its outputs between looks. [`Search()`, `Wants( root )`, `Due( now )`] |
| `physics.forcer` | `CircuitForcer` | Force, Length → Hit | Length. Pushes what its beam touches along the beam, if its owner has access to it (`CircuitPhysics.MayTouch`; never another player's props or another player). [`Push()`, `LastForce`, `LastTarget`] |
| `physics.vector_thruster` | `CircuitVectorThruster` | Force, Multiplier → | Relative. Multiplier counts as 1 until wired. [`Push()`, `Wanted()`, `Scale`, `LastForce`] |
| `physics.hoverball` | `CircuitHoverball` | On, ZVelocity → TargetZ, Z | Strength 1–20. Holds a height against gravity. [`Hold()`, `Target`, `LastForce`] |
| `physics.hydraulic` | `CircuitHydraulicController` | Length → Count | Select up to 16 accessible length constraints. A single eligible target can be picked automatically at setup. Animated constraints are excluded. [`Targets()`, `Fraction( hydraulic, units )`] |
| `physics.servo` | `CircuitServo` | Angle → AngleNow, Reached, Count | Drives selected hinges within their stops using Speed and Torque. Excludes stock motor-controlled hinges. Servo and Hydraulic recheck both ends and stop driving inaccessible targets. |
| `physics.magnet` | `CircuitMagnet` | On, Strength, Range → Holding, Count | Picks the nearest eligible body or up to Limit (1–8) in Multiple mode. Excludes players and its own assembly. Releases on power or permission loss. |
| `physics.weight` | `CircuitWeight` | Mass → Mass | BaseMass; within `MinMass`…`MaxMass`. [`Wanted()`] |
| `physics.latch` | `CircuitWeldLatch` | Weld, NoCollide → Welded, NoCollided, Target | Range 1–256. Joins what its beam touches, if its owner has access to it (`CircuitPhysics.MayJoin`). [`Find()`, `WeldJoint`, `FilterJoint`, `Joined()`] |
| `comms.radio` | `CircuitWirelessRadio` | A–D → OutA–OutD | Channel 1–9999, Shared. Owner's channel `radio:<owner>:<n>`, or `radio:*:<n>` when shared. First active sender per slot wins even at zero. Conflicts appear on the radio. Disconnecting or retuning releases the slot. |
| `comms.plug` | `CircuitDataPlug` | A–D → OutA–OutD, Connected | [`Socket`, `Carry( from )`] |
| `comms.socket` | `CircuitDataSocket` | A–D, Eject → OutA–OutD, Connected | Range 1–128, Weld. Takes the nearest free plug in range that its owner has access to (`MayTouch`); lets go on Eject or beyond twice its range. Holding Eject prevents recapture. Release clears both sides' data and removes only the connector's own weld. [`Nearest()`, `Connect( plug )`, `Release()`, `Plug`, `Hold`] |

Physics outputs are capped by `CircuitPolicy.Current().Components`. Component and Gate placements pass through `CircuitLimits` on the host. Each tool checks the selected catalogue ID against its own list before spawning.

## Tool host halves
`CircuitWireTool.Link`/`LinkPainted`/`LinkPath`/`LinkBatch`/`LinkBatches`/`Rewire`/`DisconnectExact`/`Unlink`/`Unwire` and the Component and Gate tools' `Spawn` are public `[Rpc.Host( NetFlags.OwnerOnly )]` methods so the tests can call them on the host (the RPC sits on each tool; `CircuitPlacer.Spawn` runs the chain once through the tool's `CircuitPlaceHooks`). For new objects the order is `FireToolAction()` (a listener may cancel) → `CanTarget` → hook (which checks `CircuitLimits`) → settings → `SetOwner` → network spawn → `Track` → `AddUndoObject` → `FirePostToolAction()`. Placement previews for new objects use the selected part's model and `CircuitLooks.GhostTint( look, valid )`.

For **Fading door**, keep the cancellable action and `CanTarget` checks. Resolve the owned prop root with `CircuitDoorTarget.Find` and recheck eligibility on the host in `CircuitDoorAttach.Attach`. Reject a missing, foreign or already converted prop. Attach `CircuitFadingDoor` once and refresh the existing object's network state. Apply settings to the component on the root, register only the detach token for undo, then fire the post-action. Skip ownership assignment, network spawning and object tracking for the prop.

Hold, Toggle and Timed modes share the Close override. During a fade, preserve the original tint including alpha, transform, physics and unrelated wiring. Closing restores collision once no player occupies the passage. A fading door also accepts a Build Tool blockout root. Edits go through `CircuitDoorInstall.Hooks().EditFade`, which rechecks ownership, build permission, reach (1024) and the settings the player last saw. Undo removes only the attached behaviour and its links, restores the prop and refreshes its network state.

For Wire, the host checks both endpoints and applies the data change through `CircuitWiring`. A cable's visibility and shape can change without replacing its signal connection.

## Common refusal reason codes
`circuit.refuse.unavailable`, `circuit.refuse.no_target`, `circuit.refuse.not_yours`, `circuit.refuse.no_port`, `circuit.refuse.no_wire`, `circuit.refuse.type_mismatch`, `circuit.refuse.too_many_wires`, `circuit.refuse.unknown_component`, `circuit.refuse.component_limit`, `circuit.refuse.wire_limit`, `circuit.refuse.too_fast`, `circuit.refuse.stale_preview`, `circuit.refuse.multiple`, `circuit.refuse.combine`, `circuit.refuse.duplicate_wire`, `circuit.refuse.confirm_change`, `circuit.refuse.native_links`. A reset confirmation expires after 6 seconds, covers at most 16 native pairs, and reports `too_fast` when the removal budget is spent.

## Adding a component
1. A class `Circuit<Name>` deriving `CircuitComponent` (or a gate base) with `[Title( "#circuit..." ), Icon( "..." )]`.
2. Declare ports in `DefinePorts`. For each native Number/Bool input add a `[SignalInput] float/bool` property whose setter calls `Receive( id, value )`; for each native Number/Bool output a `[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]` (or `.Bool`) property, declared with `native: true` and returned from `NativeOutput`.
3. Compute in `Evaluate` with the readers and `Set`. Time-based components return true from `Thinks` and work in `Think( delta )`.
4. Add a catalogue entry, its phrase and a placement test. Keep direct entity registrations out of the addon.

## Expression Chip
The chip is the `CircuitChip*` files under `Shared/Chip`, `Server/Chip` and `Client/Chip`; the language and limits are in [Chip.md](Chip.md).

- **Pipeline (host only).** `CircuitChipLexer` (shared, also used by the editor's colouring) → `CircuitChipParser` / `CircuitChipExpressionParser` (precedence climbing) → `CircuitChipNode` tree → `CircuitChipCompiler` with `CircuitChipStatements` / `CircuitChipExpressions` / `CircuitChipOperators` → `CircuitChipCompiled` (closures over `CircuitChipFrame`, typed globals, event handlers, the port spec) → `CircuitChipMachine` (drives runs) over `CircuitChipRuntime` (state, quotas, budgets, holograms, timers).
- **Libraries.** `CircuitChipLibrary.Table()` builds one `CircuitChipFunctions` table from `CircuitChip<Name>Lib.Register( t )` calls (core, number, string, vector, angle, array, table, timer, entity, chat, hologram, find, sound, voice). A function is `t.Fn( name, argCodes, returnCode, ( runtime, args ) => ..., cost )` or `t.Method( receiverCode, ...)`; type codes are `n s v a e r t` (`...` for variadic). Programs can only call what is in the table.
- **Ports.** `CircuitChipComponent.PortSpec` (`in:Name:type out:Name:type`) declares the layout. Number/Bool ports use native slots `In1..In8`/`Out1..Out8`. [CircuitChipSystem](../Assets/circuit/Server/Chip/CircuitChipSystem.server.csx) rebuilds declarations on load. A confirmed program replacement resets Circuit and native connections even when names match, so a reordered slot cannot silently inherit another signal.
- **Saves and dupes.** `Source`, `Includes` and `PortSpec` are properties; on enable the host recompiles (`CircuitChipSystem.Load`). A chip enabled without passing through the tool runs with `duped()` true and doesn't start when its owner already runs `MaxChipsPerPlayer` chips.
- **Safety.** A hard ops quota per tick (all runs together) and a hard wall-clock quota per run (`TimePerRunMs`, checked every 64 ops; the longest stretch between two checks is judged apart, so a GC pause or another stall of the host doesn't halt a chip, see `CircuitChipQuota`), soft ops and CPU averages per tick with a burst debt, string/collection/timer/print/find/sound/hologram caps (new hologram models: cleaned paths, `HologramModelLoadsPerTick` per chip and `HologramModelLoadsPerPlayerPerTick` per player, with `HologramModelLoadsServerPerTick` (32) for the server, counted in `CircuitChipSystemState` by Circuit tick) in `CircuitChipPolicy`. Memory: every function that copies or builds data pays ops by size before building it (`CircuitChipRuntime.SpendCells`/`SpendText`, `CircuitChipArrayLib.Store` for writes past an array's end), and `CircuitChipMemory` measures what a chip keeps between runs (globals, `$X` snapshots, `changed()` values; iterative walk; arrays and tables counted once, strings each time they are stored, since scripts can't compare string references) against `MaxChipMemoryCells`, halting it when over. The walk is timed into the tick's CPU time (so the soft time quota covers it) and runs after a run only once the ops spent since the last walk could have built as many cells as it last found, so its cost stays in proportion to paid work. Compiles (Check, Upload, Reset) are rate limited per player (`CompilesPerSecond`, in the `CircuitLimits.Compiles()` window that `CircuitLimits.Reset()` also clears, `circuit.refuse.too_fast`) and so are upload chunks and copies (`ChunksPerSecond` in `CircuitChipTool.Part` and `Copy`). Chips only hear chat from players with a pawn, and `hideChat` hides only the owner's lines unless `HideOthersChat`. The tool refuses to reprogram a chip (`circuit.chip.refuse.limit`) when its owner already runs `MaxChipsPerPlayer` other chips, and stores nothing. It refuses a new chip once the caller has that many placed, running or not. The script host allows only 128 nested script calls and that error can't be caught, so the parser, compiler and runtime budget their depth (`CircuitChipTokenStream.MaxDepth`, `CircuitChipCompiler.MaxCompileDepth`/`MaxFrames`, `CircuitChipRuntime.FrameBudget`), binary chains compile iteratively and table nesting is capped. Runs don't re-enter (a chip's own `print` reaching chat is ignored). A chip compiled by an older script generation halts with "Code changed".
- **Sharing the host.** Every running chip thinks each tick only to close its quota tick (`CircuitChipMachine.EndTick`: no allocation; quotas read the shared `CircuitClock`). A chip with tick work (`WantsTurn`: a held input change, an interval, timers, `runOnTick`, a tick event) is queued by owner, and `CircuitChipSystem.Step` (the system's `AfterThink`) gives turns one chip per owner round `CircuitChipSystemState.Ring` (a `CircuitOwnerRing`: each step starts with the owner after the last one served, and owners without turns leave it), while the owner's `OwnerTimePerTickMs` and the chip lane (`Chips`, `ServerTimePerTickMs`) last (applied as set). The lanes are charged with the quota-measured time of each run, so nested runs count once, and open again on each Circuit tick (`Roll`). A chip's `removed` event runs only while the `RemovedEvents` lane (`RemovedEventMsPerTick`) has time (`RemovedRun`, `RemovedSkipped` count them); the chip is forgotten either way. A chip's holograms past `ImmediateRoots` a tick (deleting in a loop, or `Clear` on removal, halt or reset) are handed to `CircuitRemoval.Take` under the chip's owner id (`CircuitChipHolograms.OwnerId`); their counts drop at once. Within an owner the turn list is sorted by `CircuitChipMachine.LastTurnTick` (least recently run first), and the lists are removed (pooled in `SpareTurns`) after the pass. A chip that misses its turn `Wait`s: its `PendingDelta` is added to its next turn, so timers run late, not lost. Input runs (`Evaluate`) are charged to the same budgets; over them the change is held (`InputsPending`), and so is a chat line (`PendingSaid`, latest wins, `ChatsHeld` counts them), delivered at the start of the chip's next turn. A chip that arrives with a program but isn't `Fresh` from the tool starts through `TryLoad`: within the owner's chip time and `CompilesPerSecond` (a cached program is free), else it waits in `Loads` and is retried as it thinks. `PlayerObject` reads the players once per Circuit tick (`Players`, `PlayerScans`). A chip with nothing to do (`Restful`: no tick work, nothing spent in this tick or the last, no debt, allowances full) sleeps out of the think pass (`CircuitSystem.SetThinking`) until an input, chat line, reset or new program wakes it (`CircuitChipSystem.Wake`). Scripted `reset()` restarts on the chip's next tick only within the owner's `CompilesPerSecond` (else it waits) and keeps the quota debts (`CircuitChipQuota.Carry`); the tool's reset starts clean. `CircuitChipSystem.Compile` keeps clean compiles by their bundle (`CompileCacheEntries`, oldest out first): compiled code holds no per-chip state. Hologram counts per owner and in all are kept in `CircuitChipSystemState` (`HologramsByOwner`, `HologramsTotal`) as holograms come and go. The runner hands each chat line to `CircuitChipSystem.ChatAll` once: the speaker's `ChatRunsPerSpeakerPerSecond`, then only chips that `HearsChat`.

- **Tool host halves.** `CircuitChipTool.Part` (ordered chunks, `ChunkChars` × `MaxChunks`; the host shares them as the synced `HostChunkChars`, `HostChunksPerSecond` and `HostMaxChunks`, and the owner cuts uploads with `Cut` and paces them under the rate with `Pump`), `Upload`, `Check`, `Copy`, `Reset` and `DismissLayout` are `[Rpc.Host( NetFlags.OwnerOnly )]`. `Upload`, `Copy` and `Reset` run the cancellable tool action and `CanTarget`; `Check` only compiles. `Upload`, `Check` and `Reset` work through `CircuitChipHost.Hooks()` (`CircuitChipUploads`); `Part` and `Copy` work in the tool. `CircuitChipPolicy.Allow` or, preferably, `CircuitChipPolicy.Rule` (a `CircuitChipRule` object, which survives a script reload) gates `Upload` and `Check` only, and may return its own refusal code. Once either is installed, losing it refuses with `circuit.refuse.chip_rule_lost` until it is installed again; assigning null removes it. Use `Rule`: it is the safe form. A reload that turned an `Allow` callback into one that does nothing, while leaving Circuit's own check of it working, would still allow everyone. A changed port layout is warned once (`circuit.chip.refuse.chip_layout`) and needs a second upload within 10 seconds. New chips are spawned through `CircuitLimits.Spawn` under catalogue id `chip`. Refusals: `circuit.chip.refuse.errors` (with packed diagnostics), `limit`, `too_big`, `bad_upload`, plus `chip_layout` and the shared `no_surface` (placing at nothing)/`no_target`/`not_yours`/`unavailable`/`unknown_component`/`too_fast`/`stale_preview`. The owner RPCs `Answer` and `Receive` are `[Rpc.Owner( NetFlags.HostOnly )]`; `Receive` takes at most the host's chunk count and size (`TakeDownload`). Holograms carry a `CircuitChipHologram` with the synced model name and tint, set before `NetworkSpawn` and on every change, which clients apply to their renderer.
- **Files.** `CircuitChipFiles` keeps the player's programs in `FileSystem.Data` (`circuit/chips/<path>.txt`, cleaned paths only). `CircuitChipBundle` packs a source with its includes for upload and copy.

## Door adapter

Register the game-owned callbacks on `CircuitDoorApi.Hooks()` at startup. `CircuitDoorApi.Resolve(hit)` walks up from the hit collider and stops at the closest fitted, native or game-claimed door leaf. Register the same exact-leaf predicate for client previews. Do not claim the map, a group of doors or the entire building. The claimed door's game times its own movement and relocking; Circuit applies no `UnlockSeconds` to it. Returning false for an unrelated leaf leaves it available to Sandbox. `Supported(root)` claims a specific door root. A claimed root needs all four host callbacks below. A denied action cannot fall through to Sandbox prop movement.

| Callback | Contract |
|---|---|
| `Allowed(root, caller, action)` | Check game permissions for install, use, push, pull, open, close, lock or unlock. |
| `Open(root)` and `Locked(root)` | Read current authoritative state. |
| `Act(root, caller, action)` | Execute `open`, `close`, `push`, `pull`, `lock` or `unlock` with the game's own obstruction and movement checks. Return success. Use arrives as open or close, and `install` is never sent. A locked door accepts only unlock. |

A physical OK press with an empty buffer, or pressing the lever of a locked keypad door, requests quick entry. The host verifies the current configured session and owner, checks the caller and aim, and keeps the PIN server-side. A game can supply a non-owner check with `CircuitKeypadAccess.Install(Func<Connection, GameObject, bool> grant)`. With no custom check, the host looks up the optional Safeguard delegate `buildkit.safeguard.v1.keypad` in the game script store. Keep this permission separate from editing, lock changes, PIN configuration and ordinary access to map doors.

Removal needs the door closed and unlocked and the caller allowed to install. An optional `Detach(root)` hook can also refuse it. Clients can register a matching Supported predicate for preview. The host rechecks each action. Keep PINs and ownership credentials out of synchronized state. For a game-owned installation, check that the leaf is bare and the caller has installation rights. Existing fittings cannot be replaced in place. A native `Sandbox.Mapping.Door` keeps its own rotation, slide, sound and lock logic. Without a game claim, a caller must own the native leaf directly or be a live player fitting an unowned door in a loaded map. The first installer controls the fitting through a temporary connection ID, and only they get quick entry on a map door. The map leaf remains unowned. Unlocked movement stays public. On departure Circuit retires the fitting and releases its own lock. A reciprocal native pair shares one fitting. Both leaves must be eligible and pass host permissions. A one-way link, extra incoming link, mismatched owner or changed pairing blocks the operation. The local Sandbox hinge accepts only recognized, owned static or frozen door models for new installations. Its movement uses a guarded quarter turn. Undo tracks a separate marker and leaves the door intact.

## Voice integration

Voice is offered only once a compiled adapter is installed: `CircuitVoiceAdapter.Install` sets `Buildkit.Voice.v1.Installed` in the script store, which `CircuitVoice.Available()` reads. Without it the Microphone, Voice Command gate, Speaker voice mode and Voice Controls sample are left out of the menus, help and completions, and the host refuses them. Saved devices keep their ports and wiring. Call `Install` on a dedicated server too; it returns false there but still lets the server offer and accept the parts.

The Microphone, Speaker and Voice Command gate are Circuit scripts. Speaker uses one model and two placement records. `display.sound_emitter` remains the default Sound mode. `output.voice_speaker` selects Voice mode with its own ports and approval checks. Changing modes on a wired device uses the normal connection loss review. The game must supply the audio backend on each participating client. The standalone Sandbox script environment does not expose `Sandbox.Speech.Recognition` or `Sandbox.SoundStream`. Installing Workshop content alone does not enable recording or command recognition.

The adapter is a required part of Microphone support. The Sandbox addon publisher skips compiled gameplay sources. Adding the C# files to an addon resource list cannot register the provider. For a compiled game, include the source files from [Assets/Code/Voice](../Assets/Code/Voice) in the game's client build. Install the provider once for the active scene after the game scripting context is available. `Install` is internal, so only code compiled with the adapter can choose how a recording is approved; scripts cannot.

```csharp
using Buildkit.Circuit.Voice;

// Supply a full-screen local HUD panel for the built-in prompt.
bool installed = CircuitVoiceAdapter.Install( scene, fullScreenHudPanel );
```

For a custom consent UI, use `CircuitVoiceAdapter.Install( scene, PollApproval, DismissPrompt )` instead. The adapter calls `PollApproval` with the request ID, microphone object ID and command list. Show one local prompt per request and return `0` while waiting, `1` for explicit approval or `-1` for rejection. `DismissPrompt` takes the request ID and closes only that prompt. The empty string identifies a recording request. A nonempty string identifies one recognition request with a closed list of up to eight comma-separated phrases. The approval window is ten seconds, followed by two seconds to start the approved action. Reject unknown, expired, repeated or altered requests. Never authorize based only on ownership, a server message, a Wire input or a Chip. Reserve the engine's single recognizer while using this adapter.

- **Record** requires exactly one active local player Voice component using push-to-talk, currently idle with loopback disabled. Ordinary voice chat transmission still applies. The adapter temporarily routes only the local player's loopback through a private child mixer and suppresses the local echo. Do not route other audio into that mixer.
- **Listen** uses the default input device and an installed speech language. The recognizer returns one configured index at confidence 0.7 or above. Unrecognized speech produces no match. Circuit does not keep a transcript.
- **Playback** uses a local spatial sound at the owner's speaker. The host holds one temporary clip per owner for at most 60 seconds, in up to ten chunks totaling at most 40,000 bytes of unsigned 8-bit mono audio at 8 kHz. A speaker must resolve to its owner's live Microphone through its Source input. The clip is sent back only to the owner. The host can read the uploaded audio.
- **Lifetime** changes in ownership, disconnection, device removal or a change to the microphone command list invalidate the session. Clips are excluded from saves and Blueprints. Wire and Expression read status and matches without receiving audio bytes.

`CircuitDoorExtension.Allowed` and `Unlock` also answer for another player's fitted lock (through `CircuitDoorApi.Pick`), so a game that calls them directly can no longer assume that only the door's owner passes.
