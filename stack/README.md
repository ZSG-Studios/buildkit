# Stack

Place copies of a prop in a row, in any direction, with offsets, rotation and welds.

Part of [Buildkit](../README.md). Status: Phase 1 complete (automated tests pass; see "Not automated" for what still needs a hand check in game).

## Use
Pick **Stack** from the toolgun's tool list and aim at a prop. A ghost shows where every copy will go: white when it will work, red for copies past the server's limit. The crosshair dot turns red over a prop that isn't yours or when the count is over the limit.

| Input | Does |
|---|---|
| Primary | Stack the prop under the crosshair |
| Secondary | Next direction (up, down, forward, back, left, right) |
| Reload | Reset offset and rotation to zero |

The secondary hint names the current direction ("Change direction (now up)"). While a big stack is still being placed, the primary hint reads "Stacking" and the tool's status shows how far it is ("12/40").

## Settings
**Layout**
- **Count**: how many copies (1 to 100).
- **Direction**: up, down, forward, back, left or right.
- **Relative to**: *Prop* uses the prop's own axes, so a tilted prop stacks along its tilt; *World* always uses the world's axes.
- **Offset**: extra distance between copies (x forward, y left, z up), in the same axes.
- **Rotation**: pitch, yaw and roll for each copy, about its centre.
- **Rotate each copy further**: copy 1 is turned once, copy 2 twice, and so on. In prop space the stack follows the turn, so a yaw while stacking forward makes an arc or a ring.

**Options**
- **Freeze**: copies don't move.
- **Weld**: *Chain* welds each copy to the one before it (the first to the original); *To original* welds every copy to the original.
- **No-collide neighbours**: each copy ignores the one before it (and the first ignores the original). With a chain weld the weld itself does this (no separate no-collide object), so removing that weld also lets the pair collide again.
- **Copy material / colour / physics material**: take the original's material override, tint and physics surface.

## Limits
The server decides. By default a stack may have 50 copies, you may have 500 stacked props, start 30 stacks a minute, send 10 stack requests a second and run one stack at a time ("Wait for your stack to finish"; the crosshair stays red and clicks are ignored until it does). Big stacks are placed a few copies per tick, and when many players stack at once the server shares a fixed number of copies per tick between them in turn (see Performance and limits); you get a short notice when they finish ("Props stacked: 40"). The whole stack is one undo entry, and undoing a stack that is still being placed also stops it. Undoing a stack of more than 8 copies removes them over a few ticks, newest first (about half a second for 50; "Removing props: 50"). You own every copy, and ownership rules (prop protection) apply to the prop you stack.

Sandbox's own server limits count too. Sandbox checks a tool action against its limits before it runs, but only as one object, not for every object a stack makes, so Stack checks the whole stack itself: every copy against the prop limit (and the explosive or ragdoll limit when the prop is one), and every weld and no-collide against the constraint limit. If the stack doesn't fit, nothing is placed and you're told how much room is left ("Server limit for props is 200: room for 3 more"). As in Sandbox, these limits only apply in multiplayer, and never to the host. Your copies count toward them as they are placed, tick by tick, so props you spawn by other means while a long stack runs see them; and before each tick the stack checks the room left again, so if you fill it by other means meanwhile the stack stops there with the same line. Disconnecting is different: Sandbox forgets a player who leaves, counts included (see Known limits).

## Performance and limits
Every budget lives in `StackServerHost.Policy()` (`StackPolicy`), so a host game can tune it; 0 turns a limit off.

Stack's host work runs in two time lanes per fixed step (`StackTickBudget`, read through `StackClock`). The first item of a step always runs, later ones only while the lane has time left, so a lane never spends more than its limit plus one item. Both lanes skip catch-up steps (when the engine runs a second step in the same frame, detected by `StackTickMeter`), so an overloaded server never doubles Stack's work.

| Budget | Scope | Default | Protects |
|---|---|---|---|
| `CopyMsPerTick` | server, per fixed step | 0.75 ms | The copy lane: host time for placing copies, all players together. Item cap: one copy (about 0.16 to 0.3 ms with its weld). Was unbounded in time (only counted). |
| `SpawnsPerTickTotal` | server, per fixed step | 16 (was 32) | The network creates of one step: at most 16 copies, whatever the time lane allows. |
| `SpawnsPerTick` | per player turn | 4 | One turn places at most 4 copies of the player's oldest running stack. |
| `RemovalMsPerTick` | server, per fixed step | 0.25 ms | The removal lane: host time for removing undone stacks' copies and checking undo bundles. The undo itself draws from it. Item cap: one copy. |
| `RemoveObjectsPerTick` | server, per fixed step | 64 | The network destroys of one step, counting each copy's weld and no-collide children (the time lane can't see the deferred cost of a destroy). |
| `ImmediateRoots` | per undo | 8 | An undone stack with 8 or fewer copies left goes at once; a bigger one goes over the next steps. |
| `MaxPerStack` | per stack | 50 | One click can't place a huge stack. |
| `MaxTotalProps` | per player | 500 | One player can't fill the server with stacked props. |
| `MaxTotalPropsServer` | server | 0 (off) | The whole server's stacked props: every player's copies, copies of players who left, and copies queued stacks have still to place. Off in Sandbox, where Sandbox's own per-player limits apply in multiplayer; a roleplay server sets it. |
| `MaxStacksPerMinute` | per player | 30 | Click spam. Checked before the totals below, which may walk every copy. |
| `MaxRequestsPerSecond` | per player | 10 | Request floods from a modified client: every stack request counts, refused ones too, and it is checked before anything else, so a flood costs the server a list check per request. Past it: "Slow down: 10 stack requests a second". |
| One stack at a time | per player | always | A player can't queue many stacks at once. |
| Sandbox's limits | per player | Sandbox's settings | Props, explosives, ragdolls and constraints, checked for the whole stack before it starts and for the room left before every turn of it. |
| `StackTool.DirectUndoMax` | per stack | 4 (constant) | Undo-history traffic: Sandbox sends you your whole undo history every time an object joins an undo entry, so a stack of more than 4 copies goes into the history as one hidden bundle (one update) instead of one update per copy. |
| `StackUndoBundle.SweepPerTick` | server, per fixed step | 64 (constant) | Bundles whose copies are all gone are found a budget of copies per step (in batches of 16 inside what is left of the removal lane) and removed, so they leave your undo history. |

Stack's two lanes add 1.0 ms to Buildkit's documented host total (8.0 ms per fixed step, 40% of a 20 ms tick at 50 Hz; see the Buildkit rules): the copy lane (0.75 ms) is part of the steady 8.0 ms, the removal lane (0.25 ms) runs only after an undo. The lane bound covers the timed copy work: at most 0.75 ms plus one copy (about 0.3 ms) placing. A whole step measures more — the worst copy step was 1.2 to 1.7 ms (see the table below) — because the tick also does work outside the lane: the removal lane and the undo-bundle sweep of the same step, filing new jobs under their owners, the once-a-second prune, each turn's placement report and finished-job cleanup, plus clock jitter. That bookkeeping is bounded (none of it walks every copy), the lane limits are what Buildkit's 8 ms total counts, and Stack's whole step stays under about 1.7 ms measured, under 9% of a 50 Hz tick.

**Turns go by player.** Players with a stack queued take turns (`StackOwnerRing`): each step starts with the player after the last one served, and each turn places up to 4 copies of that player's oldest running stack. A player with several stacks (a host game may allow it) gets no more turns than one with one. A step places at most 16 copies (3 to 13 measured, depending on how much time each takes), so with 64 players stacking at once a player waits at most one round of turns, about 5 to 20 steps (0.1 to 0.4 seconds at 50 steps a second); every player is served within one round.

**Undo of a big stack goes over a few steps.** Undoing a stack of more than 8 copies hands the copies to Stack's removal queue: each is flagged NotSaved and frozen at once (so it can't be targeted, stacked from or saved), a few go in the undo itself, and the rest go over the next steps, newest copy first, so what is left of a chain stays welded until it goes. A 50-copy stack is gone within about half a second; 32 or more copies show a notice ("Removing props: 50"). Props waiting to be removed still count toward Sandbox's prop and constraint limits until they are gone. Stacks of up to 8 copies, and everything Sandbox itself removes (its own undo entries, cleanup, disconnect), still go in one frame.

**Chain welds make one constraint per copy.** In chain mode with no-collide, the chain weld already has collision off between the pair, so Stack doesn't add a separate no-collide object (it used to: two networked objects per copy). Removing a chain weld with the remover or the weld tool's reload therefore also restores collision for that pair. With "To original" the weld pairs each copy with the original, so the no-collide against the copy before is still a separate object.

Housekeeping is cheap at any player count: the tick forgets players who left at most once a second (not every step), reuses its buffers instead of allocating, the server total walks the copies only when its running count says the limit may be reached (and then at most once per step however many requests arrive), and a running stack checks its newest copy plus a rolling window of 8 older ones each turn instead of every copy.

Measured in the editor (26.12.18 and 26.12.19, one machine, direct ticks; `StackBudgetTests` and `StackUndoSliceTests` log "Stack measure" lines):
| What | Before | After |
|---|---|---|
| 64 queued stacks, worst step | about 5 ms (32 copies, 4.8 to 5.8 ms) | 1.2 to 1.7 ms for the whole step (3 to 13 copies; average 1.0 to 1.1 ms); the copy lane itself is at most 0.75 ms plus one copy, the rest is the tick's untimed work listed above |
| Undo of one 50-copy welded stack, the undo frame | 0.6 to 1.7 ms, all 50 at once | a burst inside the 0.25 ms window (7 copies at 0.04 ms each in the exact test), the rest over 7 steps |
| Undo of 20 stacks of 50 in one step | 29.9 ms in one frame | 2.9 to 6.7 ms for the undo call across runs (handing 1000 copies over: about 3 to 5 µs each), at most 64 objects at once, then 13 to 16 steps of at most 0.6 ms and 64 objects |

The "before" numbers come from the Buildkit non-blocking measurements (same harness) and the earlier `StackBudgetTests` log. Direct ticks don't include the engine's own deferred work for the destroys, which lands at the start of the next frame (bounded by the 64-object cap).

## Known limits
Accepted trade-offs, with why:
- **Busy servers place stacks more slowly.** The copy lane is shared, so when many players stack at once each stack gets fewer copies per step: 64 players each stacking 50 copies (3200 in all) take at least 200 steps at 16 a step, about 4 seconds at 50 steps a second, and longer when copies cost more than 0.75 ms a step allows. That is the point: the cost per step stays flat. A player who gets no turn this step waits for the next.
- **The copy cap counts copies, not constraints.** Each copy may also get a weld (and, welded to the original, a no-collide), so one step can create up to three networked objects per copy of `SpawnsPerTickTotal`. Their time is inside the copy lane.
- **Undoing a big stack takes a few ticks.** Its copies are frozen and can't be targeted at once, but stay visible until their turn (newest first), and still count toward Sandbox's prop and constraint limits and Stack's totals until they are gone. Handing the copies over costs about 3 to 5 µs each in the undo itself (NotSaved and freezing every body), so 20 stacks of 50 undone in one step cost about 3 to 7 ms there; one stack of 50 well under 1 ms. The removal uses `Destroy()`, not `DestroyImmediate()`: the engine's docs don't say the immediate form sends the network destroy, so the destroy work lands at the start of the next frame, untimed, bounded by the 64-object cap. A script reload while copies wait loses the queue (development only); those copies stay frozen until the scene ends.
- **Sandbox's own removals stay one frame.** Undo entries of small stacks (8 copies or fewer), Sandbox's cleanup and a disconnecting player's props are removed by Sandbox all at once; Stack can't slice them (`UndoSystem` is internal).
- **Anything flagged NotSaved isn't a target.** Copies waiting in any Buildkit addon's removal queue are flagged NotSaved, and Stack refuses a prop whose root is NotSaved ("Aim at an object"), so a map prop or a game's own prop flagged NotSaved can't be stacked either.
- **The time budgets are fixed, not adaptive.** `CopyMsPerTick` and `RemovalMsPerTick` don't grow when the server is idle or shrink when it is busy; lending time between addons and per-frame (rather than per-step) budgets wait for measurements from a real 64-player server.
- **A departed player's stack may place copies for up to a second.** The tick checks who left once a second. Their stack usually stops sooner: a stack also stops as soon as its toolgun or pawn is gone.
- **The server total is a running count corrected on demand.** It is never too low (so it can't be passed), but it only notices removed copies when it gets near the limit. While the server stays near the limit, each tick with a stack request walks every recorded copy once (O(copies), bounded by the limit; more requests in the same tick reuse the count, and each player's requests are capped by `MaxRequestsPerSecond`). Copies removed since the walk are seen at the next tick's walk.
- **Only props.** Only a prop with a model can be stacked; thrusters, builder blocks and other entities are refused with "Aim at a prop". Copying them would mean copying arbitrary components, which is Blueprint's job.
- **Sandbox's limit settings are read from Sandbox's internals.** Stack reads Sandbox's limit values (`LimitsSystem.MaxPropsPerPlayer` and the others, public on an internal class) and count names (`#limit.props` and so on), because Sandbox has no public way to ask for them. A Sandbox update that renames them breaks this; the tests (`StackSandboxLimitsTests`) catch it.
- **A big stack's undo entry is a bundle.** For a stack of more than 4 copies the undo entry holds one hidden object, and undoing it removes the copies. Undo listeners (`Global.IUndoEvents`, e.g. a host game refunding on undo) see that `StackUndoBundle` object, not the copies: read its `Members`. Blueprint does the same for multi-object pastes. The undo history shows such an entry as one object. Stacks of up to 4 copies put each copy in the entry (one small history update per copy). Scripts can't add several objects to an undo entry in one go (Sandbox's `Player.Undo` is unavailable to scripts), which is why the bundle exists.
- **Sandbox's limits are checked a tick at a time.** Before each tick of a stack the room left is checked again and the copies placed are counted, so other spawns can't use the room a stack needs. Within one tick (at most `SpawnsPerTick` copies) nothing else runs, so there is no overshoot.
- **A stack left running across a map change is released, not resumed.** The queue runner goes with the old scene; the next stack request of that player stops the old stack (its original is gone) and goes ahead, and every stack request makes sure the new scene has a runner.
- **Your stacked-prop total restarts when you reconnect.** The server forgets players who leave (and stops their stack), so the copies you placed before don't count toward Stack's 500-prop total after you rejoin. Sandbox's own prop limit still counts them while you are connected, and the server-wide total (`MaxTotalPropsServer`, when set) keeps counting them until they are removed.
- **Disconnecting mid-stack: nothing is counted.** When you leave, Sandbox destroys your player data (your counts with it), so the host has no player to count the copies placed so far against. Sandbox treats every prop of a departed player the same way, and your counts start fresh when you rejoin either way.
- **The tests can't watch Sandbox count the copies.** Sandbox counts spawns only in multiplayer and never for the host, and the tests run as the host in the editor. They check that the copies are handed to Sandbox's LimitsSystem tick by tick and that a stack stops when the room runs out (`StackSandboxLimitsTests`, `StackSandboxRunningTests`, `StackToolGoneTests`, `StackToolActionTests`), not that Sandbox counts them; that part is under Not automated.
- **Two test hooks on the live host state.** `StackServerState.SandboxLimitsApply` and `CountCopies` are public and settable because the tests are separate scripts and need to change who Sandbox limits and how placed copies are counted. Both are null in play (Sandbox's own rule and LimitsSystem are used), and `ResetHost` clears them, so they change nothing unless a test sets them.

## Not automated
These need a real player with mouse and keyboard. Check them by hand in the editor's play mode:
- The ghost follows the crosshair, shows one copy per count (up to 50), and turns red past the server limit (set `StackServerHost.Policy().MaxPerStack` low to see it). The crosshair dot turns red when the count is over the limit.
- Primary stacks, the toolgun shoots its effect, and the refusal line shows when over a limit ("Stack limit is 50"). The finished notice of a stack placed over several ticks reads "Props stacked: N" (the phrase file isn't mounted in the test harness, so its wording is checked by hand).
- Secondary cycles the direction and its hint names the new one; reload zeroes offset and rotation; during a long stack (count 50, `SpawnsPerTick` 1) the primary hint reads "Stacking" and the status counts up ("12/50").
- One undo (Z) removes the whole stack, including welds, even for a stack placed over several ticks; a 20-copy stack shows as one entry in the undo history, and undoing it mid-stack stops it.
- While a long stack runs, the crosshair dot is red and primary does nothing; it turns valid again when the stack finishes.
- Stack 20 props up with rotation, weld and freeze: they stand still and hold together after unfreezing one with the physgun.
- Settings save between sessions (tool cookies) and show in Sandbox's tool menu with the Layout and Options groups and the enum titles (direction "Forward").
- Second client: the copies, welds and colours replicate, and the client's own ghost shows the host's limit and the status shows the stack's progress.
- Second client, Sandbox limits: with `sandbox.limit.props` set a few above the client's prop count, a stack bigger than the room left is refused with the server-limit line, a smaller one is placed, and Sandbox's own limit counts the copies while they are placed (spawning props from the spawn menu during a long stack is refused once the stack and the spawns fill the limit, and the stack stops when the spawns took its room). The same with welds and `sandbox.limit.constraints`. (The host is never limited by Sandbox; the tests lift that for the host to check the refusal, and check that copies of a stack whose tool went away are handed to Sandbox's counter, but only a real client shows Sandbox counting them.)
- Second client, prop protection: aiming at another player's prop turns the crosshair red, and stacking it is refused with "That isn't yours" (locally the host may use everything, so this can't be triggered by the tests).
- Second client leaving mid-stack: the stack stops, what was placed stays, and the host forgets the player (the tests prune a made-up departed player).
- Real client (`-joinlocal`), sliced undo: undo a 50-copy chain-welded stack; the copies disappear newest first over about half a second on the client too, the "Removing props: 50" notice shows, and the client never sees a copy that the host already removed come back. The tests drive the steps directly in the editor (no network, no frames between steps).
- Busy-server feel: with several clients stacking big stacks at once, every client's stack keeps making progress and the server's frame time stays flat (the tests only measure direct ticks: frame-driven measurement is open).
