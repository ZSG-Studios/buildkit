# Stack changelog

## Current Workshop build

- Games can [exclude Stack, welding or adjacent collision filters](Docs/Architecture.md#game-exclusions). The host checks each copy. Completed copies remain undoable if a restriction stops placement.
- The sheet avoids unsupported property-name lookups and keeps saved options accessible so players can turn them off.
- Hosts can [queue bulk cleanup](Docs/Architecture.md#bulk-cleanup) for independent objects that may remain active until their turn. Player undo still disables queued copies immediately.

- Use **Add rotation per copy** to build curves. Copying and attaching a weld can require different permissions. The host checks access again while a job runs.
- [Host permission API](Docs/Architecture.md#host-permission-hook) documents the optional Safeguard integration.

## Earlier development notes

- One removal mechanism: the stamped `StackRemoval` queue (updated 3bf051b) holds its object cap per fixed-step window itself, so Stack's own cap bookkeeping is gone (`StackServerState.RemovalObjectsAtBegin` removed; `StackServerHost.OpenRemoval` only opens the window now). `StackServerHost.Removed` hands an undone bundle over with the lane's budget and the queue bursts inside the current window — several undos in one step share the step's cap, and a burst between steps carries its time into the lane's next window. Re-measured: the 20 × 50 bulk undo call is unchanged (2.9 to 3.0 ms for 1000 copies, about 3 to 5 µs each), the burst and every step stay within the 64-object cap. README's measured numbers refreshed; the worst whole copy step (1.2 to 1.7 ms) is documented as lane plus the tick's untimed work, not lane alone.
- 64-player budgets (no single step stalls from Stack):
  - Copies are placed in a time lane: new `StackPolicy.CopyMsPerTick` (0.75 ms per fixed step, all players together; the first copy of a step always goes, later ones while time is left). `SpawnsPerTickTotal` 32 → 16, now a cap on network creates per step; `SpawnsPerTick` 4 stays.
  - Turns go by owner instead of by queue index: `StackServerState.Owners` (a stamped `StackOwnerRing`) and `JobsByOwner`; each turn steps the owner's oldest running job, so a player with several stacks gets no more turns than one with one. `StackJob.OwnerId` (the caller's connection id) is the key; tests set it. `State().Cursor` and the round-robin by index are gone; `Queue` stays the list of all jobs (jobs added to it are filed by the next tick, `SyncJobs`).
  - `StackJob.Step( int count, StackTickBudget budget )` times each copy into the lane.
  - Undo of a big stack is sliced: new `StackPolicy.RemovalMsPerTick` (0.25 ms), `RemoveObjectsPerTick` (64 objects, counting welds and no-collides) and `ImmediateRoots` (8). An undone bundle with more than 8 copies hands them to the stamped `StackRemoval` queue (NotSaved and frozen at once), removes a burst inside the current step's window and object cap, and the rest over the next steps, newest first, so what is left of a chain stays welded. 32 or more copies send the new notice `stack.notice.removing` ("Removing props: {count}"). Removal uses `Destroy()` (the engine docs don't say `DestroyImmediate` networks the destroy); the object cap bounds the deferred cost.
  - One undo listener per scene: new `StackUndoListener` on a hidden root (`StackUndoBundle.Root`) that every bundle hangs under, with a lookup by bundle object, so an undo costs one lookup per object it removed (was one call per bundle in the scene). `StackUndoBundle` is no longer a `Global.IUndoEvents` listener; it gains `OwnerId`, `Holder`, static `Undone( UndoEvent )`, `Find`, `Root`, `Indexed()`, `Lookups()`, `Remove()` and `ClearMembers()` (the instance `Undone( UndoEvent )` is gone), and keeps its copies in creation order. New host hook `StackHostHooks.Removed` (`StackServerHost.Removed`).
  - The queue runner measures each step (`StackTickMeter`) and both lanes skip catch-up steps (`StackServerHost.Tick( float now, bool catchUp )`). The bundle sweep runs in the removal lane in batches of 16.
  - Chain mode with no-collide makes one constraint per copy: the chain weld already has collision off for the pair, so the separate no-collide object is gone (two networked objects per copy before). `StackSandboxLimits.ConstraintsPerCopy` counts it that way. Welded to the original, the no-collide stays.
  - A prop whose root is flagged NotSaved (waiting in a removal queue) isn't a target: `StackTool.Leaving`, refused with `stack.refuse.no_target` by `Act` and `Check`, and a running job whose original is waiting to be removed stops.
  - A running job checks its newest copy and a rolling window of 8 older ones per turn (`StackJob.CopiesCheckedPerStep`) instead of every copy.
  - `PruneDeparted` builds its connected set with `StackOwners.AddConnectedIds` (so tests can simulate owners). `Clear` also forgets owner turns and lane windows and flushes the removal queue.
  - Measured (editor, direct ticks): 64 queued stacks, worst step about 5 ms before (32 copies) → 1.2 to 1.6 ms after; undoing 20 stacks of 50 at once, 29.9 ms in one frame before → a 5.0 to 6.7 ms undo call (64 objects removed at once), then 13 to 15 steps of at most 0.37 ms and 64 objects.
  - README: Performance and limits rewritten (lanes, defaults, share of the tick, removal over a few ticks, pending props still count, chain weld restores collision when removed); Known limits and Not automated updated.
  - Tested: `StackBudgetTests` (rewritten: counts by owner, the time lane at 0.2 ms a copy, 64 owners served within ceil(64 / 16) + 1 steps, an owner with three stacks, catch-up), new `StackUndoSliceTests` and `StackUndoListenerTests`, updated `StackNoCollideTests` (chain of 10: 10 welds, 0 no-collides; original: both), `StackPolicyTests`, `StackSandboxLimitsTests`, `StackSandboxRunningTests`, `StackQueueFailureTests` (two owners), and the count-based queue tests run without the time lane.
- Hostile-server fixes:
  - New `StackPolicy.MaxRequestsPerSecond` (10, in `Reset`): every stack request counts, refused ones too, checked first in `StackServerHost.Begin` (refusal `stack.refuse.requests`, "Slow down: {max} stack requests a second"). Before, refused requests weren't rate-limited and could each walk every copy.
  - `Check` now tests the per-minute stack rate before the per-player and server totals, and near `MaxTotalPropsServer` walks the copies at most once per tick (`StackServerState.AliveTotalAt`, `FitsServerTotal( int, float now )`, diagnostic `Walks`).
  - Sandbox's limits hold while a stack runs: each tick's copies are counted toward the owner's limits as they are placed (new `StackJobEvents.Placed`, one call per step), and each step places only what still fits (`StackSandboxLimits.Room`), stopping with the limit's line once the room is gone. Before, copies were counted only when the stack ended, so spawning by other means meanwhile could pass the limit by a whole stack. The test hook `CountOrphans` is now `CountCopies`.
  - A stack of more than `StackTool.DirectUndoMax` (4) copies is one hidden `StackUndoBundle` in the undo history instead of one entry object per copy, since Sandbox sends the owner their whole history for each object added. Undoing it removes the copies and stops a stack still being placed; bundles with nothing left remove themselves (`StackUndoBundle.Sweep`, 64 copies a tick from the queue tick). Undo listeners see the bundle for big stacks; read `Members`.
  - A stack left running across a map change no longer keeps its player busy: `Check` stops a stack whose original is gone or in another scene (`StackServerHost.ReleaseStale`), and `Start` makes sure the scene has a queue runner before anything else.
  - The crosshair is invalid while your stack is still being placed, and primary sends nothing then (`StackTool.CanStack`).
  - The finished notice reads "Props stacked: {count}" (was "Stacked {count} props", wrong for one).
  - README: new budgets in Performance and limits; Known limits reworded for the server total (one walk per tick near the limit), the undo bundle, per-tick Sandbox limit checks and map changes.
  - Tested: `StackRequestLimitTests`, `StackStaleTests`, `StackSandboxRunningTests`, `StackUndoBatchTests`, `StackToolTests` (crosshair), updated `StackToolActionTests` and `StackServerTotalTests`.
- Scale (many players):
  - New `StackPolicy.SpawnsPerTickTotal` (32): all queued stacks together place at most this many copies per fixed update, shared round-robin from the stack after the last one served, so the per-tick cost stays flat as the player count grows (64 players stacking at once was 256 copies a tick). Measured: about 5 ms for a tick of 32 copies in the editor.
  - New `StackPolicy.MaxTotalPropsServer` (0, off): a server-wide total of stacked copies (all players, players who left, and copies queued stacks have still to place), refusal `stack.refuse.server_total`. Checked against a running count that is corrected only near the limit.
  - The queue tick forgets departed players at most once a second instead of every fixed update, and reuses its buffers instead of allocating (no `ToList`, `HashSet` or LINQ per tick). `StackServerHost.Tick( float now )` takes the time for tests.
  - `StackJob.Step( 0 )` now places nothing (the job waits for its turn); it used to place one.
  - Copies of players who left keep counting toward the server total until removed.
  - README: new "Performance and limits" section listing every budget; Known limits for the shared budget, constraints per copy, the one-second prune and the running count.
  - Tested: `StackBudgetTests` (round-robin shares, 0 lifts it, 64 stacks at 32 a tick, reused buffers), `StackTickPruneTests`, `StackServerTotalTests`.
- Wave 4:
  - README: in Limits, "went away" means the toolgun or the pawn; a disconnect isn't counted (Sandbox forgets departed players). Known limits now list that, that the tests can't watch Sandbox count copies, and the two test hooks on the host state.
- Wave 3:
  - The tool's status shows a running stack's progress as numbers ("12/40", new synced `PendingTotal`), like Blueprint's paste.
  - The crosshair turns red over a prop that isn't yours (the host already refused it).
  - Wording matches the other Buildkit tools: "Stacking", "Wait for your stack to finish", and the direction "Forward" (was "Front"; the enum value `StackDirection.Front` is unchanged).
  - Copies of a stack whose tool or player went away mid-stack are now counted toward the owner's Sandbox limits by the host (`StackSandboxLimits.Count`), so they no longer escape Sandbox's prop and constraint limits.
  - Stopping a stack never throws, even when its end callbacks fail, so one broken stack can't stop the queue, pruning or `Clear` from handling the others.
  - Tested: the host's check refuses a stack past Sandbox's limits (through a test override of who Sandbox limits), and the host counts orphaned copies but not finished ones a second time.
  - README: `## Rules` is now `## Limits`, with a new `## Known limits` section for the accepted trade-offs.
- Review fixes:
  - The end of a stack no longer touches a tool or player that went away while it was placed (it used to call `Track` and `FirePostToolAction` on a removed tool).
  - The host action path is split into `StackTool.Act` and tested end to end: tool action and listener cancel, missing host hook, clamped RPC values, one undo entry, caller-owned copies and constraints, post tool action with the copies.
  - Sandbox's own prop, explosive, ragdoll and constraint limits are checked for the whole stack before it is queued (`StackSandboxLimits`, refusal `stack.refuse.server_limit`); before, a player near Sandbox's prop limit could pass it by a whole stack.
  - Players who leave are forgotten and their running stack stopped.
  - A stack that throws is stopped without stalling the queue; a stack stops when its original stops being a usable prop or its owner loses access.
  - The tool status is gone: it translated phrases at run time, which scripts can't do, so reading it threw every frame. The hints now show the direction and a running stack.
  - 22 test classes.
- Stack tool: count, direction (up/down/front/back/left/right) relative to the prop or the world, offset, rotation, rotate per item.
- Options: freeze, weld chain or to the original, no-collide neighbours, copy material, colour and physics material.
- Live ghost preview tinted with the shared ghost look; copies past the host limit show invalid.
- Host: clamped requests, `StackPolicy` (per stack, total, rate, spawns per tick), one stack at a time per player, queued spawning, one undo group, owner set on copies and constraints.
- Pure placement math in `StackPlacement` with exact play-mode tests; 17 test classes cover placement, clamping, rate, source finding, refusals, jobs, welds, no-collide, copy options, freeze and the queue.
- Project scaffold: tool, host contract, shared look, phrases.
