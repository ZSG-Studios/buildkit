# Align API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

## Host permission hook

Picks read references. Moving a prop checks the movable root and any distinct clicked child with `duplicate = false`. Denying either returns `align.refuse.not_yours` before the move or undo marker. A changed root invalidates the action.

| Host API | Purpose |
|---|---|
| `AlignBuildGuard.Use( AlignBuildRule rule )` | Install the consumer's rule. An object survives a script reload. Passing `null` clears it. |
| `AlignBuildGuard.Rule()` | Return the installed rule or `null`. |
| `AlignBuildGuard.Allows( Connection caller, GameObject target, bool duplicate )` | Check the additional policy only. Returns true with nothing installed. Stock checks still apply. |
| `AlignBuildGuard.Install( func )`, `Current()` | Older form, still works: a delegate that overrides the rule until passed `null`. A script reload can drop it. |

Install once from a server adapter in a game that loads both Align and Safeguard. Skip this example if the game already installs the [Buildkit bridge](../../play/Assets/Server/BuildkitSafeguardBridge.server.csx).

```csharp
public sealed class AlignSafeguardRule : AlignBuildRule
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
AlignBuildGuard.Use( new AlignSafeguardRule() );
```

Keep `Allows` read-only. An exception, a nested call to this guard or replacing the rule during a check denies that check. To compose policies, keep the previous `Rule()` and require both to pass.

## Game exclusions

Install the same rules on the host and each client. The settings sheet builds its choices when opened. With no exclusions it uses the standard action dropdown. A restricted sheet preserves the saved action and offers buttons for the allowed choices. A rule can only deny an action. Ownership and host permission checks still apply.

| Shared API | Behaviour |
|---|---|
| `AlignGameItems.Exclude( string[] ids )` | Adds exclusions for the script lifetime. Returns false for invalid input without applying any IDs. |
| `AlignGameItems.Restrict( string[] ids )` | Returns a `System.Action` that releases just this temporary scope, or null for invalid input. Repeated release is harmless. |
| `AlignGameItems.Allows( string id )` | Checks one exact, case-sensitive ID against all exclusions. An action ID alone does not check the whole tool. |
| `AlignGameItems.Revision()` | Advances when a new permanent ID is added or a temporary scope is added or released. |
| `AlignActionRequest.Item( AlignActionMode mode )` | Maps MoveToPoint, AlignLines, RotateAroundLine, Mirror, SnapToGrid, Offset, NudgeMove and NudgeRotate to `move`, `lines`, `rotate`, `mirror`, `snap`, `offset`, `nudge_move` and `nudge_rotate`, respectively. Unknown modes return null. |
| `AlignActionRequest.Permitted( AlignActionMode mode )` | Checks both `align` and the action ID. Use a known mode. The host validates the enum separately. |

Both registration methods reject a null array, blank IDs and IDs with leading or trailing whitespace. They accept unknown IDs, so check spelling. Use `lines` to block line alignment alone. Excluding `align` blocks picks, averages, construct edits and actions through `AlignServerHost`.

`AlignActions.Act` checks the mode before solving and again immediately before moving the prop. A changed mode or a new exclusion during authorization returns `align.refuse.unavailable` without creating an undo marker. Existing undo entries remain usable.

## How it fits together
- **Tool** (`Shared/AlignTool.csx`): secondary fire sends a pick to the host, primary fire sends an action, reload clears. Every request goes `[Rpc.Host( NetFlags.OwnerOnly )]` → `FireToolAction()` → (actions only) `CanTarget()` → an `AlignHost.Hooks()` hook → `AddUndoObject` → `FirePostToolAction()`. Picks and averages fire as secondary, actions as primary, and removing or clearing constructs as reload, so a host game can cancel any of them. Picks don't check ownership: picking only reads the clicked object, so anyone's prop or the map can be a reference. The crosshair is red over the map, over players (the host refuses to move them) and over objects the local player has no access to. Reload only offers "Clear", and only sends a request, while there is a construct or a pending click.
- **Constructs** live in the tool's `AlignConstructSet` on the host. After every change the host sends the owner a copy as one string (`AlignConstructCodec`). The owner draws them (`Client/AlignConstructDraw.csx`) and lists them in the settings sheet (`Client/AlignConstructSheet.csx`). `ReceiveConstructs` is `[Rpc.Owner( NetFlags.HostOnly )]`, so another client can't send the owner a made-up list, and `Decode` reads at most `MaxItems` constructs from at most `MaxLength` characters.
- **Host** (`Server/*.server.csx`): `AlignServerHost` admits a request (caller present, under the player's `MaxRequestsPerSecond`, then with time left in the step's request lane (`RequestsMsPerTick`), then under the server's `MaxRequestsPerTickTotal` for this step, refused `rate` or `server_busy`; players who left are forgotten first, at most every `AlignRateLimit.PruneInterval` seconds and only when the player list, read through `AlignOwners`, is trusted) and times it into `AlignServerHost.Meter()`, `AlignRequestCheck` refuses enum values that name nothing and roots another addon is removing, `AlignPicker` builds constructs, `AlignActions` clamps the request and solves it with `AlignMath`, `AlignMover` moves the object and makes an `AlignUndoMarker`.
- **Performance**: Align has no tick, runner or queue. Each request runs in its RPC; the server-wide caps per step bound it at `MaxRequestsPerTickTotal` requests and `RequestsMsPerTick` of host time (the step's first request always runs, so the worst step is the time cap plus one request), and `AlignRequestMeter` measures it (an `AlignTickBudget` lane, one window per step stamp, limited by `RequestsMsPerTick`; 0 measures only). The stamped helpers `AlignClock`, `AlignTickBudget`, `AlignTickMeter` and `AlignOwners` come from `shared/server/` (generated, never hand-edited); Align skips the removal queue and owner ring templates. `AlignUndoIndex.Clear` keeps `DestroyImmediate`: it is a test and host-reset path, never a runtime one, over at most `MaxUndoMarkersTotal` hidden, unnetworked markers.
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
| `AlignTool.CanAim` | Shared | `static bool CanAim( SelectionPoint select, Connection viewer )` | The crosshair: valid, not the map, not a player, and the viewer has access. |
| `AlignTool.HasConstructs`, `ClearHint()` | Shared | `bool`, `string` | Whether there is a construct or pending click; the reload hint (`#align.hint.clear`, or null with nothing to clear, when reload does nothing). |
| `AlignHostHooks.Pick` | Shared (set on host) | `Func<Connection, AlignPickRequest, string>` | Null or a refusal reason code. |
| `AlignHostHooks.Average` | Shared (set on host) | `Func<Connection, AlignConstructSet, string>` | Null or a refusal reason code. |
| `AlignHostHooks.Act` | Shared (set on host) | `Func<Connection, AlignActionRequest, AlignActionResult>` | Never null. |
| `AlignHostHooks.Edit` | Shared (set on host) | `Func<Connection, string>` | Whether the caller may change their construct list now. Null or a refusal reason code. |
| `AlignHost.Hooks()` | Shared | `AlignHostHooks` | `Server/AlignServerHost.server.csx` sets `Host`; on clients it is null and every call refuses. No delegates, so a hotload cannot drop them. |
| `AlignConstruct` | Shared | `Kind, Source, Anchored, Anchor, LocalOrigin, LocalDirection, IsLive, WorldOrigin(), WorldDirection(), static Create( kind, source, anchor, worldOrigin, worldDirection )` | Anchored constructs follow their object. |
| `AlignConstructSet` | Shared | `Items, Pending, PendingMode, Version, Add, RemoveAt, Clear, Prune, AddPending, ClearPending, Replace, Resolve( kind, slot, exclude ), ResolveIndex, PointPositions()` | Slot 0 = first fitting; slot n = exactly item n. |
| `AlignConstructCodec` | Shared | `string Encode( AlignConstructSet )`, `bool Decode( string, Func<Guid, GameObject>, AlignConstructSet )`, consts `MaxItems` (256), `MaxPending` (4), `MaxLength` | Owner copy. Falls back to a world snapshot when the anchor isn't found. `Decode` keeps at most `MaxItems` constructs and `MaxPending` clicks, and ignores data longer than `MaxLength` (returns false, set unchanged). |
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
| `AlignServerHost.Rate()` | Host | `AlignRateLimit` | Each player's recent requests, and the server-wide count of this step. Every pick, average, action and list change through the hooks counts toward the player's limit, refused or not; only those under it count toward the step. |
| `AlignServerHost.Admit( Guid playerId, double step, float now )` | Host | `string` | The admission rule below the request layer: `rate` over the player's `MaxRequestsPerSecond`, then `server_busy` when the step stamped `step` has spent `RequestsMsPerTick` (its first request always runs), then `server_busy` over `MaxRequestsPerTickTotal` in that step. A request the time cap refuses takes no count slot. The hooks pass `Time.NowDouble` and `Time.Now`. Example: tests drive 64 `AlignOwners` simulated owners through it. |
| `AlignServerHost.Meter()` | Host | `AlignRequestMeter` | What admitted requests cost. Example: `AlignServerHost.Meter().LargestModelPointMs`. |
| `AlignRequestMeter` | Host | `AlignTickBudget Requests` (lane "Requests", one window per step stamp, limited by `RequestsMsPerTick`; 0 = measure only), `LargestPickMs`, `LargestModelPointMs`, `LargestAverageMs`, `LargestActMs`, `LargestMs`, `long Measured`, `bool HasTime( double step, double limitMs )`, `double Mark( double step, double limitMs )`, `double Charge( double markedAt )`, `Clear()` | `Mark` opens a new stamp's window with the limit; an open stamp keeps the limit it was opened with. `HasTime` is the cap test `Admit` uses: a stamp with no window, or a window with no items yet, always has time. Requests are charged even when they throw (`try/finally` in `AlignServerHost`). List changes aren't timed (they are a list edit on the tool). |
| `AlignClock`, `AlignTickBudget`, `AlignTickMeter`, `AlignOwners` | Host | see `Docs/Rules.md` | Generated from `shared/server/`. Align uses `AlignClock` and `AlignTickBudget` for its meter and `AlignOwners` for the connected-player set; `AlignTickMeter` is stamped but unused (no tick). |
| `AlignServerHost.Edit( Connection )`, `PruneDeparted()`, `Prune( Scene, HashSet<Guid> connected, Connection caller )`, `Trusted( HashSet<Guid> connected, Connection caller )` | Host | `string`, `int`, `int`, `bool` | `Edit` admits a list change. `PruneDeparted` forgets players not in `Connection.All` now (request times and undo markers in the active scene); requests do it on their own every `AlignRateLimit.PruneInterval` seconds. `Prune` skips a list `Trusted` rejects: empty (a game may hide `Connection.All`) or missing the caller. Example: `AlignServerHost.PruneDeparted()`. |
| `AlignPolicy` | Host | `MaxConstructs` (32), `ConstructCap` (read-only: `MaxConstructs` clamped to `AlignConstructCodec.MaxItems`, what picks are refused at), `MaxReach` (4608), `BoundsSlack` (16), `MaxMoveDistance` (16384), `MaxOffset` (4096), `MinGrid` (0.125), `MaxGrid` (1024), `MaxUndoMarkers` (128 per player), `MaxUndoMarkersTotal` (4096 server-wide, 0 = no limit), `MaxRequestsPerSecond` (10, 0 = no limit), `MaxRequestsPerTickTotal` (8 per step server-wide, 0 = no limit), `RequestsMsPerTick` (2 ms of host time per step server-wide, 0 = measure only), `Reset()` | Permissive defaults; `Reset()` restores them. Example: `AlignServerHost.Policy().Reset()`. |
| `AlignRateLimit` | Host | `bool TryUse( Guid player, float now, int perSecond )`, `bool TryUseStep( double stamp, int perStep )`, `double Step`, `int StepCount`, `int Count( Guid player )`, `int Players`, `int Prune( HashSet<Guid> connected )`, `bool PruneDue( float now, float interval )`, `Clear()`, `const Window` (1 s), `const PruneInterval` (5 s) | Sliding one-second window per player, and one server-wide count per step stamp (a new stamp starts a new count; `Clear` forgets it). `Prune` ignores an empty set; `PruneDue` is true at most once per interval (or when the clock went back). |
| `AlignRequestCheck` | Host | `bool Known( AlignPickMode / AlignActionMode / AlignSpace / AlignNudgeDirection / AlignActionRequest )`, `bool Finite( Vector3 )`, `bool Pending( GameObject clicked )` | Refuses enum numbers that name no value (RPCs carry enums as numbers). `Pending` is true when the clicked object's scene root or networked root is flagged `NotSaved` and isn't Align's (`align_undo`): a root in another addon's removal queue, a Circuit chip hologram, or any third-party or host-game `NotSaved` root; picks (not on the map) and actions refuse it with `no_target`. |
| `AlignPicker.Pick( AlignPickRequest )`, `AlignPicker.Average( AlignConstructSet )` | Host | `string` | Build constructs. |
| `AlignActions.Act( Connection, AlignActionRequest )` | Host | `AlignActionResult` | Check enums, re-check access to the object that moves (its root), clamp, solve, move. `Solve( request, current, out result )` is the pure part. |
| `AlignMover.MovableRoot( GameObject )`, `Place( GameObject, Transform )`, `Move( Connection, GameObject, Transform )`, `Move( Guid ownerId, GameObject, Transform )`, `int Trim( Scene, Guid ownerId, int keep )`, `int PruneDeparted( Scene, HashSet<Guid> connected )` | Host | | `Move` trims the owner's and the server's oldest markers, then returns the new `AlignUndoMarker`. `PruneDeparted` removes markers of players who left (markers with no owner stay; an empty set removes nothing). Both go through `AlignServerHost.Undo()`. |
| `AlignUndoMarker` | Host | `Component`: `Record, Restore, Restored, Count, OwnerId, Age, Listed, Holder` | Puts objects back when its undo runs (`AlignServerHost.Undo().Undone( e )` finds it by its object, then calls `Restore`). `Listed` and `Holder` belong to the index. Destroying it unlists it. |
| `AlignServerHost.Undo()` | Host | `AlignUndoIndex` | Every live marker. Example: `AlignServerHost.Undo().CountOf( caller.Id )`. |
| `AlignUndoIndex` | Host | `Count`, `Owners`, `QueueLength`, `CountOf( Guid )`, `QueueLengthOf( Guid )`, `Oldest()`, `Find( GameObject )`, `Root( Scene )`, `Add( marker, Guid owner )`, `int Trim( Guid owner, int keep )`, `int TrimTotal( int keep )`, `int PruneDeparted( Scene, HashSet<Guid> )`, `int Undone( UndoEvent )`, `Forget( marker )`, `Clear()`, `const CompactSlack` (32) | Lazy-removal queues: a marker removed out of order stays as a dead entry until it reaches the front or the queue holds more than twice its live count plus `CompactSlack`, then the queue is rebuilt. Each step costs O(markers removed). |
| `AlignUndoListener` | Host | `Component, Global.IUndoEvents`: `OnUndone( UndoEvent )` | The one undo listener, on the markers' root. |
| `AlignModelPoints.NearestBone`, `NearestAttachment` | Host | `Vector3? ( GameObject clicked, Vector3 near )` | |

## Refusal codes
`align.refuse.` + `not_yours`, `no_target`, `unavailable`, `no_player` (a tool with no player can't add an undo entry), `world`, `player`, `too_far`, `bad_point`, `no_bounds`, `no_bones`, `no_attachments`, `degenerate`, `full`, `need_points`, `need_lines`, `need_line`, `need_plane`, `bad_setting` (an enum value that names nothing), `rate` (over `MaxRequestsPerSecond`), `server_busy` (over `RequestsMsPerTick` or `MaxRequestsPerTickTotal` this step). `no_target` also covers any root flagged `NotSaved` that Align didn't make, not only another addon's removal queue.
