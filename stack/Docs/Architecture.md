# Stack API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

## How a stack flows
1. The owner presses primary on a prop. `StackTool` sends its settings to the host (`Stack` RPC, `Rpc.Host( NetFlags.OwnerOnly )`).
2. Host: `FireToolAction` → `CanTarget` → `StackRequest.From` (clamps every value) → `StackHost.Hooks().Start`.
3. `StackServerHost.Check` applies the rules: a real caller, a prop target (`StackSource.Find`), access, then `StackPolicy` (per stack, busy, total, rate) and the world limit.
4. `StackServerHost.Begin` works out every placement with `StackPlacement.PlaceAll` and queues a `StackJob`. `StackQueueRunner` (one hidden, unsaved, unnetworked object) calls `StackServerHost.Tick` each fixed update, which places `SpawnsPerTick` copies per job.
5. Each copy: `StackCopier.Spawn` (owner set before `NetworkSpawn`), then welds and no-collide from `StackConstraints`. The tool adds it to one undo group (`AddUndoObject` with the job's group). When the job ends the tool calls `Track` and `FirePostToolAction`.

| Name | Side | Signature | Notes / example |
|---|---|---|---|
| `StackTool` | Shared | `ToolMode`, ClassName `stack` | The toolgun tool. Stable class name and `[Property]` names: `Count`, `Direction`, `Space`, `Offset`, `Turn`, `RotatePerItem`, `Freeze`, `Weld`, `NoCollide`, `CopyMaterial`, `CopyColour`, `CopyPhysics`. |
| `StackTool.Layout()` | Shared | `StackLayout Layout()` | The current settings as a layout. |
| `StackTool.HostMaxPerStack` | Shared (synced from host) | `int` | The policy's per-stack limit, so the ghost tints copies past it invalid. |
| `StackTool.Pending` | Shared (synced from host) | `int` | Copies of the running stack still to come (shown in the tool status). |
| `StackDirection` | Shared | `enum { Up, Down, Front, Back, Left, Right }` | Stable values (sent as ints). |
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
| `StackRefusal` | Shared | `Reason`, `Tokens`; `Of( reason )`, `Limit( reason, max )` | A refusal reason code plus phrase tokens. |
| `StackStart` | Shared | `Caller`, `Target`, `Request`, `Events` | The argument of the `Start` hook. |
| `StackJobEvents` | Shared | `Func<bool> Alive`, `Action<GameObject,int> Spawned`, `Action<List<GameObject>> Finished` | How the host reports a queued stack. |
| `StackHostHooks.Start` | Shared (set on host) | `Func<StackStart, StackRefusal>` | Checks and queues a stack; null when queued. |
| `StackHostHooks.MaxPerStack` | Shared (set on host) | `Func<int>` | The policy's per-stack limit (0 = none). |
| `StackHost.Hooks()` | Shared | `StackHostHooks` | Filled in by `Server/StackServerHost.server.csx` on the host; hooks are null on clients. |
| `StackToolText.Next` / `DirectionKey` | Shared | `StackDirection Next( StackDirection )`, `string DirectionKey( StackDirection )` | Direction cycling and its phrase. |
| `StackServerHost.Policy()` | Host | `StackPolicy` | Change the limits: `StackServerHost.Policy().MaxPerStack = 20;` |
| `StackServerHost.Check` | Host | `StackRefusal Check( Connection caller, GameObject target, StackRequest request, float now )` | Rules and policy, no side effects. |
| `StackServerHost.Start` | Host | `StackRefusal Start( Connection, GameObject, StackRequest, StackJobEvents )` | Check, queue, and make sure the runner exists. |
| `StackServerHost.Begin` | Host | `StackJob Begin( Connection, GameObject, StackRequest, StackJobEvents, out StackRefusal )` | Check and queue without the runner (tests drive it). |
| `StackServerHost.Placements` | Host | `List<Transform> Placements( GameObject source, StackRequest request )` | The placement math for a prop. |
| `StackServerHost.Tick` | Host | `void Tick()` | Steps every queued job by `SpawnsPerTick`. |
| `StackServerHost.Clear` | Host | `void Clear( Scene scene )` | Stops all jobs, forgets player state, removes the runner. |
| `StackServerHost.State()` | Host | `StackServerState` | `Policy`, `Queue`, `Players`, `For( Connection )`. |
| `StackPolicy` | Host | `MaxPerStack` (50), `MaxTotalProps` (500), `MaxStacksPerMinute` (30), `SpawnsPerTick` (4), `Reset()` | 0 or less means no limit (spawns per tick is at least 1). |
| `StackJob` | Host | `Step( int count )`, `Stop()`, `Copies()`, `Remaining()`, `Done` | One queued stack. Stops early when the original or a placed copy is gone, or `Events.Alive` says no. |
| `StackCopier.Spawn` | Host | `GameObject Spawn( GameObject source, Transform at, StackRequest request, Connection owner )` | One networked copy: model, skin, body groups, scale; material, tint, surface by option; freeze. |
| `StackConstraints.Weld` / `NoCollide` | Host | `GameObject Weld( GameObject copy, GameObject other, bool collide, Connection owner )`, `GameObject NoCollide( GameObject copy, GameObject other, Connection owner )` | A rigid `FixedJoint` or a `PhysicsFilter` on a child of the copy, tagged `constraint`. |
| `StackRate` | Host | `bool Allows( List<float> times, float now, int perMinute )`, `void Record( List<float>, float )` | Sliding one-minute window. |
| `StackQueueRunner` | Host | `Component`; `Ensure( Scene )`, `Remove( Scene )` | Drives the queue. |
| `StackLook` | Shared | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `StackRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |

## Refusal reason codes
`stack.refuse.unavailable`, `stack.refuse.no_target`, `stack.refuse.not_prop`, `stack.refuse.not_yours`, `stack.refuse.limit` ({max}), `stack.refuse.busy`, `stack.refuse.total` ({max}), `stack.refuse.rate` ({max}), `stack.refuse.out_of_world`.

## Placement math
Copies are laid out by their bounds centre. One step is the prop's size along the direction (in prop space the bounds size on that local axis times scale; in world space the size of the rotated box's world-aligned bounds) plus the offset, in the layout's frame. Copy n's centre is the source centre plus n steps, and its rotation is the source rotation times the turn, applied about the bounds centre. With rotate-per-item, copy n is turned n times; in prop space each step is half in the previous copy's frame and half in the next one's (a yaw while stacking forward makes an arc), in world space the stack stays on the world axis.
