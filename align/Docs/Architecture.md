# Align API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

## How it fits together
- **Tool** (`Shared/AlignTool.csx`): secondary fire sends a pick to the host, primary fire sends an action, reload clears. Every request goes `[Rpc.Host( NetFlags.OwnerOnly )]` → `FireToolAction()` → (actions only) `CanTarget()` → an `AlignHost.Hooks()` hook → `AddUndoObject` → `FirePostToolAction()`. Picks and averages fire as secondary, actions as primary, and removing or clearing constructs as reload, so a host game can cancel any of them. Picks don't check ownership: picking only reads the clicked object, so anyone's prop or the map can be a reference. The crosshair is red over the map and over objects the local player has no access to.
- **Constructs** live in the tool's `AlignConstructSet` on the host. After every change the host sends the owner a copy as one string (`AlignConstructCodec`). The owner draws them (`Client/AlignConstructDraw.csx`) and lists them in the settings sheet (`Client/AlignConstructSheet.csx`).
- **Host** (`Server/*.server.csx`): `AlignServerHost` admits a request (caller present, under `AlignRateLimit`; players who left are forgotten first, at most every `AlignRateLimit.PruneInterval` seconds and only when the player list is trusted), `AlignRequestCheck` refuses enum values that name nothing, `AlignPicker` builds constructs, `AlignActions` clamps the request and solves it with `AlignMath`, `AlignMover` moves the object and makes an `AlignUndoMarker`.
- **Undo**: Sandbox's undo removes objects, so each action makes one hidden, unsaved, unnetworked marker object and adds it to the player's undo. Markers hang under one hidden `align undo` root per scene and are listed in `AlignServerHost.Undo()` (an `AlignUndoIndex`: per-player and server-wide first-in first-out queues plus a lookup by object). The root's single `AlignUndoListener` (`Global.IUndoEvents`) looks up each object an undo removed and the matching marker puts the moved object back. Trimming (`MaxUndoMarkers`, `MaxUndoMarkersTotal`) and pruning pop from the queues, never scan the scene. One action is one undo entry.

## Shared
| Name | Side | Signature | Notes |
|---|---|---|---|
| `AlignTool` | Shared | `ToolMode, ICustomSettingsSheet`, ClassName `align` | The toolgun tool. Stable class name and `[Property]` names. |
| `AlignTool.Constructs` | Shared | `AlignConstructSet` | Authoritative on the host, a copy on the owner. |
| `AlignTool.RunPick` | Host | `string RunPick( Connection caller, AlignPickMode mode, GameObject target, Transform localHit )` | Pick through the hook, then send the owner the list. Null or a reason code. |
| `AlignTool.RunAction` | Host | `string RunAction( Connection caller, AlignActionRequest request )` | Act through the hook and add the undo entry. Caller has passed `FireToolAction`/`CanTarget`. Refuses (`no_player`) without a player, since there would be no undo history. |
| `AlignTool.RunAverage` | Host | `string RunAverage( Connection caller )` | Add a point at the average of the points. |
| `AlignTool.Pick( SelectionPoint, AlignPickMode )`, `Apply( SelectionPoint, AlignActionMode, sourceSlot, targetSlot, moveOntoLine, reverseLine, rotateAngle, gridSize, gridAngle, offsetPosition, offsetAngles, space, nudgeDirection, nudgeStep, nudgeAngle )` | Owner → host RPC | | Secondary and primary fire. |
| `AlignTool.AverageConstructs`, `RemoveConstruct( int index )`, `ClearConstructs()` | Owner → host RPC | | Used by the sheet and reload. Average fires as secondary; remove and clear go through `EditConstructs`. |
| `AlignTool.EditConstructs` | Host | `bool EditConstructs( Connection caller, bool clear, int index )` | `FireToolAction( Reload )` → `AlignHostHooks.Edit` (rate limit) → clear or remove → send the list → `FirePostToolAction`. Returns whether it ran. |
| `AlignTool.SourceIndex()`, `TargetIndex( int source )` | Shared | `int` | List indexes the current action would use, or -1. |
| `AlignHostHooks.Pick` | Shared (set on host) | `Func<Connection, AlignPickRequest, string>` | Null or a refusal reason code. |
| `AlignHostHooks.Average` | Shared (set on host) | `Func<Connection, AlignConstructSet, string>` | Null or a refusal reason code. |
| `AlignHostHooks.Act` | Shared (set on host) | `Func<Connection, AlignActionRequest, AlignActionResult>` | Never null. |
| `AlignHostHooks.Edit` | Shared (set on host) | `Func<Connection, string>` | Whether the caller may change their construct list now. Null or a refusal reason code. |
| `AlignHost.Hooks()` | Shared | `AlignHostHooks` | Filled in by `Server/AlignServerHost.server.csx`; null hooks on clients. |
| `AlignConstruct` | Shared | `Kind, Source, Anchored, Anchor, LocalOrigin, LocalDirection, IsLive, WorldOrigin(), WorldDirection(), static Create( kind, source, anchor, worldOrigin, worldDirection )` | Anchored constructs follow their object. |
| `AlignConstructSet` | Shared | `Items, Pending, PendingMode, Version, Add, RemoveAt, Clear, Prune, AddPending, ClearPending, Replace, Resolve( kind, slot, exclude ), ResolveIndex, PointPositions()` | Slot 0 = first fitting; slot n = exactly item n. |
| `AlignConstructCodec` | Shared | `string Encode( AlignConstructSet )`, `void Decode( string, Func<Guid, GameObject>, AlignConstructSet )` | Owner copy. Falls back to a world snapshot when the anchor isn't found. |
| `AlignMath` | Shared | `Midpoint, Average, Direction, Normalize, PlaneNormal, ShortestArc, AnyPerpendicular, Translate, MovePointToPoint, RotateAround, RotateAroundLine, AlignLineToLine, ReflectPoint, ReflectVector, Mirror, Snap (float/Vector3/Angles), SnapToGrid, Offset, Axis, NudgeMove, NudgeRotate, IsFinite` | Pure functions; the exact math of every action. Example: `AlignMath.RotateAroundLine( tx, Vector3.Zero, Vector3.Up, 90 )` (right-hand rule). |
| `AlignPickRules` | Shared | `ClicksNeeded( mode ), Makes( mode ), SourceKind( action ), TargetKind( action ), ActionHint( action ), PickHint( mode, pendingClicks )` | |
| `AlignPickRequest`, `AlignActionRequest`, `AlignActionResult` | Shared | data classes | Every client value in a request is checked or clamped on the host. |
| `AlignConstructKind`, `AlignPickMode`, `AlignActionMode`, `AlignSpace`, `AlignNudgeDirection` | Shared | enums | Stable values (saved in tool presets). |
| `AlignLook` | Shared | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated). |
| `AlignConstructDraw` | Owner | `Draw( Scene, AlignConstructSet, sourceIndex, targetIndex )`, `List<AlignDrawSegment> Segments( set, sourceIndex, targetIndex )`, consts `PointSize`, `LineLength`, `PlaneSize` | `Segments` is the pure part (what lines, in which colour); `Draw` puts them on the debug overlay. |
| `AlignDrawSegment` | Owner | `From`, `To`, `Color` | One drawn line. |
| `AlignRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal. |

## Host
| Name | Side | Signature | Notes |
|---|---|---|---|
| `AlignServerHost.Policy()` | Host | `AlignPolicy` | Change its properties to tighten limits (DarkRP Next adapter). |
| `AlignServerHost.Rate()` | Host | `AlignRateLimit` | Each player's recent requests. Every pick, average, action and list change through the hooks counts, refused or not. |
| `AlignServerHost.Edit( Connection )`, `PruneDeparted()`, `Prune( Scene, HashSet<Guid> connected, Connection caller )`, `Trusted( HashSet<Guid> connected, Connection caller )` | Host | `string`, `int`, `int`, `bool` | `Edit` admits a list change. `PruneDeparted` forgets players not in `Connection.All` now (request times and undo markers in the active scene); requests do it on their own every `AlignRateLimit.PruneInterval` seconds. `Prune` skips a list `Trusted` rejects: empty (a game may hide `Connection.All`) or missing the caller. Example: `AlignServerHost.PruneDeparted()`. |
| `AlignPolicy` | Host | `MaxConstructs` (32), `MaxReach` (4608), `BoundsSlack` (16), `MaxMoveDistance` (16384), `MaxOffset` (4096), `MinGrid` (0.125), `MaxGrid` (1024), `MaxUndoMarkers` (128 per player), `MaxUndoMarkersTotal` (4096 server-wide, 0 = no limit), `MaxRequestsPerSecond` (10, 0 = no limit), `Reset()` | Permissive defaults; `Reset()` restores them. Example: `AlignServerHost.Policy().Reset()`. |
| `AlignRateLimit` | Host | `bool TryUse( Guid player, float now, int perSecond )`, `int Count( Guid player )`, `int Players`, `int Prune( HashSet<Guid> connected )`, `bool PruneDue( float now, float interval )`, `Clear()`, `const Window` (1 s), `const PruneInterval` (5 s) | Sliding one-second window per player. `Prune` ignores an empty set; `PruneDue` is true at most once per interval (or when the clock went back). |
| `AlignRequestCheck` | Host | `bool Known( AlignPickMode / AlignActionMode / AlignSpace / AlignNudgeDirection / AlignActionRequest )`, `bool Finite( Vector3 )` | Refuses enum numbers that name no value (RPCs carry enums as numbers). |
| `AlignPicker.Pick( AlignPickRequest )`, `AlignPicker.Average( AlignConstructSet )` | Host | `string` | Build constructs. |
| `AlignActions.Act( Connection, AlignActionRequest )` | Host | `AlignActionResult` | Check enums, re-check access to the object that moves (its root), clamp, solve, move. `Solve( request, current, out result )` is the pure part. |
| `AlignMover.MovableRoot( GameObject )`, `Place( GameObject, Transform )`, `Move( Connection, GameObject, Transform )`, `Move( Guid ownerId, GameObject, Transform )`, `int Trim( Scene, Guid ownerId, int keep )`, `int PruneDeparted( Scene, HashSet<Guid> connected )` | Host | | `Move` trims the owner's and the server's oldest markers, then returns the new `AlignUndoMarker`. `PruneDeparted` removes markers of players who left (markers with no owner stay; an empty set removes nothing). Both go through `AlignServerHost.Undo()`. |
| `AlignUndoMarker` | Host | `Component`: `Record, Restore, Undone( UndoEvent ), Restored, Count, OwnerId, Age, Listed, Holder` | Puts objects back when its undo runs. `Listed` and `Holder` belong to the index. Destroying it unlists it. |
| `AlignServerHost.Undo()` | Host | `AlignUndoIndex` | Every live marker. Example: `AlignServerHost.Undo().CountOf( caller.Id )`. |
| `AlignUndoIndex` | Host | `Count`, `Owners`, `QueueLength`, `CountOf( Guid )`, `QueueLengthOf( Guid )`, `Oldest()`, `Find( GameObject )`, `Root( Scene )`, `Add( marker, Guid owner )`, `int Trim( Guid owner, int keep )`, `int TrimTotal( int keep )`, `int PruneDeparted( Scene, HashSet<Guid> )`, `int Undone( UndoEvent )`, `Forget( marker )`, `Clear()`, `const CompactSlack` (32) | Lazy-removal queues: a marker removed out of order stays as a dead entry until it reaches the front or the queue holds more than twice its live count plus `CompactSlack`, then the queue is rebuilt. Each step costs O(markers removed). |
| `AlignUndoListener` | Host | `Component, Global.IUndoEvents`: `OnUndone( UndoEvent )` | The one undo listener, on the markers' root. |
| `AlignModelPoints.NearestBone`, `NearestAttachment` | Host | `Vector3? ( GameObject clicked, Vector3 near )` | |

## Refusal codes
`align.refuse.` + `not_yours`, `no_target`, `unavailable`, `no_player` (a tool with no player can't add an undo entry), `world`, `player`, `too_far`, `bad_point`, `no_bounds`, `no_bones`, `no_attachments`, `degenerate`, `full`, `need_points`, `need_lines`, `need_line`, `need_plane`, `bad_setting` (an enum value that names nothing), `rate` (over `MaxRequestsPerSecond`).
