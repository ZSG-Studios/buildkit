# Align changelog

## Current Workshop build

- Games can disable Align or individual actions. The settings sheet offers the remaining actions and keeps the saved selection. If that selection is blocked, choose another action under **Primary does**.
- The host rechecks the selected action after permission callbacks. If the action changes or becomes unavailable, the prop stays put and no undo entry is added.

- Select **Secondary picks** to mark reference geometry, then choose **Primary does** to move a prop. The host checks the clicked part and the movable root before applying a change.
- [Host permission API](Docs/Architecture.md#host-permission-hook) documents the optional Safeguard integration.

## Earlier development notes

### 64 players
- New `AlignPolicy.MaxRequestsPerTickTotal` (8 per step server-wide, 0 = off, in `Reset()`): past it a request is refused with the new phrase `align.refuse.server_busy` ("The server is busy: try again"). The per-player `MaxRequestsPerSecond` (10) still applies first, and a request it refuses takes no server slot.
- New `AlignPolicy.RequestsMsPerTick` (2 ms of host time per step server-wide, 0 = measure only, in `Reset()`): once a step's requests have spent it, the rest are refused `align.refuse.server_busy` like the count cap. The step's first request always runs, so the worst Align step is the cap plus one request, about 2.6 ms on harness numbers (with the cap off, 8 times the slowest request is about 5 ms if all are model-point picks; before, up to 640 requests from 64 players could land in one step). A request the time cap refuses takes no slot of `MaxRequestsPerTickTotal`.
- `AlignServerHost.Admit( Guid, double step, float now )` is the admission rule below the request layer (player rate, then the step's time, then the step's count), and the connected-player set comes from `AlignOwners.AddConnectedIds` (one reused set), so tests drive 64 simulated owners.
- Every admitted pick, average and action is timed into `AlignServerHost.Meter()` (`AlignRequestMeter`: one "Requests" `AlignTickBudget` lane per step, bounded by `RequestsMsPerTick`, and the slowest request of each kind), and the time is charged even when a request throws. Harness: a move 0.11-0.16 ms, the slowest model-point pick 0.33-0.62 ms, so no per-model cache was needed.
- Picks and actions refuse a root flagged `NotSaved` that Align didn't make with `no_target` (`AlignRequestCheck.Pending`) — another addon's pending removal, a Circuit chip hologram, or any third-party or host-game `NotSaved` root, since Align can only see the flag, not who set it.
- `AlignUndoIndex.Clear` is documented as a test and reset path only (it keeps `DestroyImmediate` over at most 4096 hidden, unnetworked markers).
- New tests: `AlignServerRateTests`, `AlignPendingTargetTests`, `AlignRequestCostTests` (each request kind keeps within about three times its measured warm cost), `AlignRequestLaneTests` (the time cap, on the clock override). Uses the stamped `AlignClock`, `AlignTickBudget`, `AlignTickMeter` and `AlignOwners`.
### Audit fixes
- `ReceiveConstructs` is `[Rpc.Owner( NetFlags.HostOnly )]`: another client can no longer push a made-up construct list (or a huge string to decode) into a player's tool.
- `AlignConstructCodec.Decode` keeps at most `MaxItems` (256) constructs and `MaxPending` (4) clicks, ignores data longer than `MaxLength`, and returns whether it replaced the set. The host refuses picks at `AlignPolicy.ConstructCap` (`MaxConstructs`, never above `MaxItems`), so the owner's copy always matches.
- Reload shows "Clear" only when there is a construct or pending click, and with nothing to clear it sends no request (it no longer spends the rate limit or fires a reload tool action).
- The crosshair is red over players, whom the host refuses to move (`AlignTool.CanAim`).
- Removed `AlignUndoMarker.Undone( UndoEvent )`: undos go through `AlignServerHost.Undo().Undone`, which finds the marker by its object.

### Scale
- Undo markers are listed in `AlignServerHost.Undo()` (`AlignUndoIndex`): per-player and server-wide first-in first-out queues and a lookup by object. A move trims by popping the oldest instead of scanning and sorting every marker in the scene (0.018 ms per move with 2048 markers listed, against 2.7 ms for one scene scan), and pruning players who left walks only the players with markers.
- One `AlignUndoListener` per scene answers every undo with a lookup per removed object; markers are no longer each a `Global.IUndoEvents` listener.
- Markers hang under one hidden, unsaved, unnetworked `align undo` root, so they aren't scene roots.
- New `AlignPolicy.MaxUndoMarkersTotal` (4096, 0 = off): the server's oldest marker goes past it, whoever made it. In `Reset()`.
- `AlignMover.Move( Guid ownerId, … )` overload; `Trim` returns how many it removed. `AlignUndoMarker.OwnerId` is set by the index; changing it afterwards no longer moves the marker to another player.
- README: a "Performance and limits" section listing every budget.
### Wave 3
- `AlignPolicy.Reset()` puts every limit back to its default (as `StackPolicy` and `BlueprintPolicy` have).
- Players who left are looked for at most every 5 seconds (`AlignRateLimit.PruneInterval`), not on every request, and their undo markers are removed on any request, not only actions.
- A player list that is empty (a game hiding `Connection.All`) or missing the caller forgets nobody, so it can't remove every undo marker and break undo of earlier actions.

### Finishing pass
- Removing and clearing constructs and averaging points go through the host game's tool-action events (reload and secondary), so a host game can cancel them, and removing and clearing count against the request rate limit (new hook `AlignHostHooks.Edit`).
- Players who leave are forgotten: their request times on every request, their undo markers on the next action.
- The pick switches name every multi-click mode explicitly; an unknown one is refused instead of falling into the plane branch.
- A tool with no player refuses with "You need to be playing to do that" instead of "Align isn't running on this server".
- The crosshair is red over objects you can't move, not only over the map.
- Settings are ordered by group (`Order`), and worded like the rest of Buildkit: *Relative to* (was *Axes*), *Move step* (was *Step*), *Turn step* (was *Angle step* in the Nudge group).
- The construct sheet uses Sandbox's themed `UIButton`s, with an icon-only remove button ("Remove" tooltip), and its heading uses the settings group header style.
- README follows the Buildkit layout: an input table, Settings, Limits, Known limits and Not automated.

### Review fixes
- The host refuses pick modes, actions, axes and nudge directions that name no value ("That setting isn't valid"), instead of letting a modified client reach a default branch (an unknown pick mode could index past its clicks).
- Per-player rate limit: `AlignPolicy.MaxRequestsPerSecond` (10, 0 = off) over picks, averages and actions, refused with "Slow down a little".
- The host re-checks access to the object that actually moves (the clicked object's networked root), not only the clicked one.
- A construct whose position or direction isn't a real number (from a model's bones or attachments, or an average) is refused.
- A tool with no player refuses actions instead of moving without an undo entry.
- The settings sheet uses only Sandbox theme variables and mixins (no pixel sizes apart from hairline borders).
- The world drawing is worked out as segments first, so tests check what is drawn and in which colour.

### First version
- Constructs: points (hit, bounding-box centre, nearest bone, nearest attachment, midpoint, average), lines (two points, hit normal) and planes (hit normal, three points). Stored per player on the host, anchored to the object they were picked on, copied to the owner.
- Actions: move point to point, align line to line (optionally onto it, optionally reversed), rotate around a line, mirror across a plane, snap to grid (position and angles), local/world offsets, nudge move and nudge rotate. Every client value is clamped by `AlignPolicy`.
- One undo entry per action, through hidden undo markers that put the object back.
- Construct list sheet (with the tool's settings), world drawing of constructs, multi-click progress in the pick hint.
- Pure `AlignMath` with play-mode tests for every action, pick, refusal, codec and undo.
- Project scaffold: tool, host contract, shared look, phrases.
