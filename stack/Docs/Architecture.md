# Stack API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

## How a stack flows
1. The owner presses primary on a prop. `StackTool` sends its settings to the host (`Stack` RPC, `Rpc.Host( NetFlags.OwnerOnly )`).
2. Host: the RPC clamps every value (`StackRequest.From`) and calls `StackTool.Act`: `FireToolAction` (a listener may cancel: a quiet refusal, the listener already told the player) → target access (what `CanTarget` checks, for the caller) → `StackHost.Hooks().Start` (null on clients: `stack.refuse.unavailable`).
3. `StackServerHost.Check` applies the rules: a real caller, a prop target (`StackSource.Find`), access, then `StackPolicy` (per stack, busy, total), Sandbox's own limits for the whole stack (`StackSandboxLimits`), the rate and the world limit.
4. `StackServerHost.Begin` forgets players who left (`PruneDeparted`), works out every placement with `StackPlacement.PlaceAll` and queues a `StackJob`. `StackQueueRunner` (one hidden, unsaved, unnetworked object) calls `StackServerHost.Tick` each fixed update, which stops departed players' stacks and places `SpawnsPerTick` copies per job. A job that throws is stopped and dropped.
5. Each copy: `StackCopier.Spawn` (owner set before `NetworkSpawn`), then welds and no-collide from `StackConstraints`. The tool adds it to one undo group (`AddUndoObject` with the job's group). When the job ends the tool calls `Track` and `FirePostToolAction`, so Sandbox counts the copies (and their constraints) toward the player's limits. If the tool or its player's pawn went away first (a disconnect is not counted: Sandbox destroys a departed player's PlayerData, so `TrackNow` has no one to count against), the stack stops, the tool is left alone, and the host hands the copies placed so far to Sandbox's LimitsSystem itself (`StackSandboxLimits.Count`).

A job stops early, keeping what it placed, when its original is gone or no longer a usable prop, the owner lost access to it, a copy was removed (undone), or the tool or player is gone.

| Name | Side | Signature | Notes / example |
|---|---|---|---|
| `StackTool` | Shared | `ToolMode`, ClassName `stack` | The toolgun tool. Stable class name and `[Property]` names: `Count`, `Direction`, `Space`, `Offset`, `Turn`, `RotatePerItem`, `Freeze`, `Weld`, `NoCollide`, `CopyMaterial`, `CopyColour`, `CopyPhysics`. |
| `StackTool.Layout()` | Shared | `StackLayout Layout()` | The current settings as a layout. |
| `StackTool.Stack` | Shared (RPC to host) | `[Rpc.Host( NetFlags.OwnerOnly )] void Stack( GameObject target, int count, int direction, int space, Vector3 offset, Angles turn, bool rotatePerItem, bool freeze, int weld, bool noCollide, bool copyMaterial, bool copyColour, bool copyPhysics )` | Owner â†’ host. Clamps with `StackRequest.From`, calls `Act` and sends any refusal line. |
| `StackTool.Act` | Host | `StackRefusal Act( Connection caller, GameObject target, StackRequest request )` | The whole host action chain (see the flow above). Null when queued. Tests call it directly: `tool.Act( Connection.Local, prop, request )`. |
| `StackTool.HostMaxPerStack` | Shared (synced from host) | `int` | The policy's per-stack limit, so the ghost tints copies past it invalid. |
| `StackTool.Pending` | Shared (synced from host) | `int` | Copies of the running stack still to come (the primary hint reads "Stacking" while it is above 0). |
| `StackTool.PendingTotal` | Shared (synced from host) | `int` | The running stack's size, set with `Pending`; 0 when none runs. |
| `StackTool.Status` | Shared | `ToolStatus?` | Number-only progress of a running stack (`"12/40"`, from `StackToolText.Progress`), else null. |
| `StackDirection` | Shared | `enum { Up, Down, Front, Back, Left, Right }` | Stable values (sent as ints). `Front` is shown to players as "Forward". |
| `StackSpace` | Shared | `enum { Prop, World }` | Frame of direction and offset. |
| `StackWeld` | Shared | `enum { None, Chain, Original }` | Weld mode. |
| `StackLayout` | Shared | `Direction`, `Space`, `Offset`, `Rotation` (Angles), `RotatePerItem` | Input to the placement math. |
| `StackPlacement.PlaceAll` | Shared | `List<Transform> PlaceAll( StackLayout layout, Transform source, BBox bounds, int count )` | Pure. `StackPlacement.PlaceAll( new StackLayout { Direction = StackDirection.Up }, prop.WorldTransform, model.Bounds, 5 )`. |
| `StackPlacement.Place` | Shared | `Transform Place( StackLayout, Transform source, BBox bounds, int index )` | Copy `index` (1-based; 0 is the source). |
| `StackPlacement.Step` / `Extent` / `Axis` | Shared | see file | The step between copies and its parts. |
| `StackPlacement.InWorld` | Shared | `bool InWorld( Transform )` | Finite and within `WorldLimit` (65536) on every axis. |
| `StackRequest.From` | Shared (used on host) | `StackRequest From( int count, int direction, int space, Vector3 offset, Angles rotation, bool rotatePerItem, bool freeze, int weld, bool noCollide, bool copyMaterial, bool copyColour, bool copyPhysics )` | Clamps untrusted values: count 1..1000, offsets ±4096, angles ±360, unknown enums to defaults, NaN to 0. |
| `StackSource.Find` | Shared | `GameObject Find( GameObject hit )` | The prop object behind a hit (self or ancestor with a `Prop` and a model), or null for world, players and non-props. |
| `StackSource.Bounds` | Shared | `BBox Bounds( GameObject source )` | The prop model's bounds. |
| `StackRefusal` | Shared | `Reason`, `Tokens`; `Of( reason )`, `Limit( reason, max )`, `Quiet()` | A refusal reason code plus phrase tokens. `Quiet()` has no reason: a tool action listener cancelled and already told the player. |
| `StackStart` | Shared | `Caller`, `Target`, `Request`, `Events` | The argument of the `Start` hook. |
| `StackJobEvents` | Shared | `Func<bool> Alive`, `Action<GameObject,int> Spawned`, `Action<List<GameObject>> Finished` | How the host reports a queued stack. |
| `StackHostHooks.Start` | Shared (set on host) | `Func<StackStart, StackRefusal>` | Checks and queues a stack; null when queued. |
| `StackHostHooks.MaxPerStack` | Shared (set on host) | `Func<int>` | The policy's per-stack limit (0 = none). |
| `StackHost.Hooks()` | Shared | `StackHostHooks` | Filled in by `Server/StackServerHost.server.csx` on the host; hooks are null on clients. |
| `StackToolText.Next` / `DirectionHint` / `StackHint` / `Progress` | Shared | `StackDirection Next( StackDirection )`, `string DirectionHint( StackDirection )`, `string StackHint( int pending )`, `string Progress( int pending, int total )` | Direction cycling, the secondary and primary hints (whole phrases: scripts can't fill in phrase tokens), and the status text (numbers only, so it needs no translation). |
| `StackServerHost.Policy()` | Host | `StackPolicy` | Change the limits: `StackServerHost.Policy().MaxPerStack = 20;` |
| `StackServerHost.Check` | Host | `StackRefusal Check( Connection caller, GameObject target, StackRequest request, float now )` | Rules and policy, no side effects. |
| `StackServerHost.Start` | Host | `StackRefusal Start( Connection, GameObject, StackRequest, StackJobEvents )` | Check, queue, and make sure the runner exists. |
| `StackServerHost.Begin` | Host | `StackJob Begin( Connection, GameObject, StackRequest, StackJobEvents, out StackRefusal )` | Check and queue without the runner (tests drive it). |
| `StackServerHost.Placements` | Host | `List<Transform> Placements( GameObject source, StackRequest request )` | The placement math for a prop. |
| `StackServerHost.Tick` | Host | `void Tick()` | Stops departed players' jobs, then steps every queued job by `SpawnsPerTick`. A job that throws is logged, stopped and dropped; the other jobs still run that tick. |
| `StackServerHost.PruneDeparted` | Host | `int PruneDeparted()` | Forgets players no longer in `Connection.All` and stops their stack. Run by `Begin` and `Tick`. |
| `StackServerHost.Clear` | Host | `void Clear( Scene scene )` | Stops all jobs, forgets player state, removes the runner. |
| `StackServerHost.State()` | Host | `StackServerState` | `Policy`, `Queue`, `Players`, `For( Connection )`, `Prune( HashSet<Guid> connected )`; test overrides `SandboxLimitsApply` (`Func<Connection,bool>`, null: Sandbox's rule) and `CountOrphans` (`Action<Connection,List<GameObject>>`, null: Sandbox's LimitsSystem). |
| `StackPolicy` | Host | `MaxPerStack` (50), `MaxTotalProps` (500), `MaxStacksPerMinute` (30), `SpawnsPerTick` (4), `Reset()` | 0 or less means no limit (spawns per tick is at least 1). |
| `StackJob` | Host | `Step( int count )`, `Stop()`, `Copies()`, `Remaining()`, `Done` | One queued stack. `Stop()` never throws: if the end callbacks throw it logs a warning and the job is still done. Stops early when the original is gone or no longer a usable prop, the owner lost access to it, a placed copy is gone, or `Events.Alive` says no. |
| `StackSandboxLimits` | Host | `StackRefusal Check( Connection caller, GameObject source, StackRequest request )`; `Count( Connection owner, List<GameObject> copies )` (copies of a stack whose tool went away, through `CountOrphans` or `Track`), `Track( Connection, List<GameObject> )` (`scene.GetSystem<LimitsSystem>().TrackNow`: scripts can't read `LimitsSystem.Current`); `Fits( PlayerData, GameObject, StackRequest )`, `Over( category, max, used, adding )`, `Applies( Connection )`, `ConstraintsPerCopy( StackRequest )`, `Used( PlayerData, category )`, `IsExplosive( Model )`, `IsRagdoll( Model )` | Sandbox's per-player prop, explosive, ragdoll and constraint limits for the whole stack, mirroring its LimitsSystem: multiplayer only, never the host, below zero is off. Maximums are read from `LimitsSystem.MaxPropsPerPlayer` etc. (public static on an internal class: scripts can read it), counts from `PlayerData.SpawnCounts`. |
| `StackCopier.Spawn` | Host | `GameObject Spawn( GameObject source, Transform at, StackRequest request, Connection owner )` | One networked copy: model, skin, body groups, scale; material, tint, surface by option; freeze. |
| `StackConstraints.Weld` / `NoCollide` | Host | `GameObject Weld( GameObject copy, GameObject other, bool collide, Connection owner )`, `GameObject NoCollide( GameObject copy, GameObject other, Connection owner )` | A rigid `FixedJoint` or a `PhysicsFilter` on a child of the copy, tagged `constraint`. |
| `StackRate` | Host | `bool Allows( List<float> times, float now, int perMinute )`, `void Record( List<float>, float )` | Sliding one-minute window. |
| `StackQueueRunner` | Host | `Component`; `Ensure( Scene )`, `Remove( Scene )` | Drives the queue. |
| `StackLook` | Shared | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `StackRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |

## Refusal reason codes
`stack.refuse.unavailable`, `stack.refuse.no_target`, `stack.refuse.not_prop`, `stack.refuse.not_yours`, `stack.refuse.limit` ({max}), `stack.refuse.busy`, `stack.refuse.total` ({max}), `stack.refuse.rate` ({max}), `stack.refuse.out_of_world`, `stack.refuse.server_limit` ({category} as Sandbox's phrase such as `#limit.props`, {max}, {left}). A cancelled tool action sends no line of its own.

## Placement math
Copies are laid out by their bounds centre. One step is the prop's size along the direction (in prop space the bounds size on that local axis times scale; in world space the size of the rotated box's world-aligned bounds) plus the offset, in the layout's frame. Copy n's centre is the source centre plus n steps, and its rotation is the source rotation times the turn, applied about the bounds centre. With rotate-per-item, copy n is turned n times; in prop space each step is half in the previous copy's frame and half in the next one's (a yaw while stacking forward makes an arc), in world space the stack stays on the world axis.
