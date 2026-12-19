# Buildkit scale benchmarks

The `integration/Tests/BuildkitScale*Tests.csx` tests build large scenes on the host with all four addons
loaded and time the host's work with `Stopwatch`. They aim at servers with many players (64 and more),
each building wired contraptions, chips, big pastes and stacks at once. Each test asserts budgets about
5 to 10 times the measured numbers, so a busy machine doesn't make them flaky, while a change that makes
something several times slower still fails.

## Reading the numbers
A passing test returns nothing, so each benchmark also writes its numbers to the editor console as one
Info line starting with `[buildkit scale]`. To see them in the `Test.ps1` output instead, set
`BuildkitScale.Show` to `true` in `integration/Tests/BuildkitScale.csx` and run
`tools/Test.ps1 -Only integration -Scale -Filter Scale` (the benchmarks only run with `-Scale`): every benchmark then reports its numbers as a failure.
Set it back to `false` before committing.

The numbers below come from the harness editor in play mode on the development PC (scripts interpreted,
editor at below-normal priority), measured on 2026-12-19 after the Circuit, Chip, Blueprint, Stack and
Align scale changes of that day. Where a number moved between runs, the range is shown.

## Results

### 2000 wired gates (`BuildkitScaleCircuitTests`)
100 chains of 20 `gate.add` gates on bare owned objects (no model or physics, so the numbers are
Circuit's own), each gate's `A` wired from the previous gate's `Out` with `CircuitWiring.Link` (1900
wires, 3800 link objects). One owner.

| Measure | Measured | Budget |
|---|---|---|
| Build and wire 2000 gates | 170–210 ms | 2000 ms |
| Idle tick (`CircuitSystem.Step`, nothing changes), average of 20 | 0.29–0.33 ms (max 0.4) | 3 ms |
| Busy tick (every gate's free input changes, default budgets), average of 20 | 21.9–22.0 ms (max 22.4) | 150 ms |
| Evaluations per busy tick / components left waiting | 460–467 / about 1990 | not asserted |
| Ticks for the held-back work to settle after the last change | 5 (max 11.6 ms each) | at most 500, each under 150 ms |
| Remove all 2000 (`DestroyImmediate`, then `Prune`) | 25–37 ms | 300 ms |

An idle tick costs only what is active, so placed but idle gates cost almost nothing per tick (before
that day's Circuit changes the same idle tick took 7.5 ms). Without budgets a busy tick of all 2000
evaluations took 46–50 ms (about 23 µs per evaluation). Circuit's `MaxWorkMsPerOwnerPerTick` (8 ms) now
stops one owner after about 460 evaluations; the rest waits, and inputs that change again before their
turn are evaluated once. The busy tick above also includes the test's own 2000 input changes. Every
chain still ends with the full sum once the work settles.

### 200 busy chips (`BuildkitScaleChipTests`)
200 chips of one owner, each running a loop in its tick event. The loop length is calibrated at run time
(about 2.03 ops per loop turn) so one run spends 90% of a quota: first `SoftOpsPerTick` (about 449 ops,
which a chip may spend forever), then `OpsPerTick` (about 3600 ops, a burst). `TimePerRunMs` is raised
for the test so only the ops quotas and the shared time budgets are under test.

| Measure | Measured | Budget |
|---|---|---|
| Place and compile 200 chips (one compile, cached) | 290–320 ms | not asserted |
| Steady tick, average (ticks until every chip ran once) | 10.4–10.8 ms (max 15.8) | 100 ms |
| Steady turns per tick, time per run | 5.5–5.9 turns, 1.85 ms | not asserted |
| Burst tick, max of 20 | 14.1–14.8 ms (1 turn per tick, 13.9 ms per run) | 150 ms |
| Ticks until every chip had its first turn | 195–196 (of at most 201) | at most one tick per chip |
| Runs per chip in that window | 1 to 6 | not asserted |
| No chip passes the hard quota or halts | holds | must hold |

Chips take turns within `OwnerTimePerTickMs` (8 ms; one owner here) and `ServerTimePerTickMs` (12 ms),
and a budget is checked before a run starts, so a tick is bounded by the budget plus one run (at most a
hard-quota run, about 14 ms here). Without those shared budgets the same work would cost about 375 ms
per tick (steady) and 2.8 s per tick (burst): the per-chip quotas alone don't bound a server.

The turn order is fair in count but not in latency: the thinker rotation starts one place later each
tick, so with about 6 turns per tick a chip runs about 6 ticks in a row and then waits about 190 ticks
(close to 3 s at 66 ticks per second). See the shared change requests below.

### 500-prop paste (`BuildkitScaleBlueprintTests`)
A 25 × 20 grid of owned props (model, box collider, frozen body), copied with an area copy and pasted
through `BlueprintHost.Hooks().Paste`, then the scene's `BlueprintPasteDriver`s are ticked as the engine
does once per update until the paste is in.

| Measure | Measured | Budget |
|---|---|---|
| Area copy of 500 props (about 1.6 million characters) | 51–58 ms | 500 ms |
| Paste request (reads all 500 objects in that call) | 334–357 ms | 3000 ms |
| Roots per tick | 4 (`PastePerTick`), 125 ticks | at most `PastePerTick` |
| Paste ticks after the request, average / p95 / max | 0.13–0.22 / 0.2–0.4 / 0.6–2.4 ms | max 25 ms |
| Slowest paste tick | 3.3–19 ms | 200 ms |
| Whole paste, host time | 364–375 ms | 3000 ms |

Bringing the roots in is cheap and well sliced. Reading the paste is not: the host reads (deserializes)
every object of a paste in one go so references between them resolve, about 0.7 ms per prop, so a
500-prop paste costs one tick of about 350 ms. `PrepareObjectsPerTick` (100) keeps a second paste from
being read in the same tick, but a single paste bigger than it is still read alone in its tick. See the
shared change requests below.

### 20 stacks of 50 (`BuildkitScaleStackTests`)
20 sources, each with a queued `StackJob` of 50 chain-welded, no-collided, frozen copies (1000 copies,
about 2000 constraints), all in the queue at once as if 20 players started a stack in the same tick.
The harness has one connection, so every job is owned by it; each job is its own queue entry, which is
what `StackServerHost.Tick` hands its budget out over.

| Measure | Measured | Budget |
|---|---|---|
| Copies per tick | 32 (`SpawnsPerTickTotal`; `SpawnsPerTick` is 4 per stack) | at most the policy's cap |
| Ticks until every stack had placed a copy | 3 | within one round of the shared budget, plus one |
| Tick time, average / p95 / max | 2.4–3.1 / 3.6–4.4 / 4.3–6.3 ms | max 50 ms |
| Host time per copy (copy, weld and no-collide) | 0.08–0.10 ms | not asserted |
| All 20 stacks, host time | 78–101 ms over 32 ticks | 1000 ms |

The server-wide spawn budget keeps a tick at a few milliseconds however many players stack: 64 players
each stacking 50 take about 100 ticks (1.5 s) to finish, at the same cost per tick.

### Memory after create-and-clean cycles (`BuildkitScaleMemoryTests`)
Each cycle wires 300 gates in chains, runs 10 chips, stacks 50 welded copies, pastes a 100-prop
blueprint, ticks it all and cleans up the way the rigs do. After one warm-up cycle, three more cycles
run (about 140 ms each, 160–690 ms for the first). Then 22 host collections (Circuit's live components,
entries, listeners, sources, queues, readouts, watches and per-owner counts; Chip's machines, failed,
fresh, resets and turns; Stack's queue and players; Blueprint's sessions, running and queued pastes) and
the scene's live objects, counted by name, must be back where they were. They are, and the chip
compile cache stays within `CompileCacheEntries`.

## What can't be measured here
- **The managed heap.** `GC` (and the engine's `PerformanceStats`) are unavailable to scripts, and a test
  runs inside one frame, so nothing is collected between "before" and "after". The memory test checks
  instead that nothing removed stays reachable from the addons' static state or the scene, which is
  where a leak would come from. Heap growth over a long session needs the engine's profiler on a real
  server.
- **Real clients and bandwidth.** The harness has no network session: `NetworkSpawn` brings objects in
  without sending anything, and there is only the host's own connection. Snapshot sizes for a joining
  player, `[Sync]` traffic (readouts, chip outputs, screens), the cost of networking pasted and stacked
  objects and their constraints, and Blueprint's paced transfers to many players aren't measured.
- **Many owners.** Every benchmark runs as one connection. Stack's round-robin is exercised over separate
  jobs, but per-owner budgets (Circuit's `MaxWorkPerOwnerPerTick`, Chip's `OwnerTimePerTickMs`,
  Blueprint's and Stack's per-player state) can't be split across real players here.
- **Physics and rendering.** Physics never steps inside a test, so the cost of simulating 1000 welded
  bodies, of pasted constraints settling, or of rendering wire beams and holograms isn't included.
- **Frame pacing.** The benchmarks call the tick functions directly, back to back, inside one frame.
  They measure host CPU per tick, not how ticks land on frames, garbage collection pauses or a fixed
  update that runs several ticks to catch up.
- **The machine.** Numbers depend on the PC and on what else runs; the budgets leave room for that.

## Shared change requests
- **Chip turn order.** The thinker rotation starts at `Tick % Count`, one place later each tick, so with
  many busy chips per owner each chip runs several ticks in a row and then waits for nearly a full lap
  (195 ticks for 200 chips here). Resuming after the last chip that got a turn (as Stack's cursor does)
  would give each chip a turn every `Chips / TurnsPerTick` ticks (about 35 here).
- **Blueprint paste reading.** A paste is read in one call (about 350 ms for 500 props). Reading big
  pastes over several ticks, or a smaller default `MaxObjects`, would keep one paste from stalling the
  server for a third of a second.
