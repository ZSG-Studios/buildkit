# Buildkit scale benchmarks

The `integration/Tests/BuildkitScale*Tests.csx` tests exercise Circuit, Blueprint, Stack and Align
in the shared Play project. They time host work with `Stopwatch`. They aim at servers with many players (64 and more),
each building wired contraptions, chips, big pastes and stacks at once. Each test asserts budgets about
5 to 10 times the measured numbers, so a busy machine doesn't make them flaky, while a change that makes
something several times slower still fails.

Play also mounts Access and Safeguard. The scale workloads do not establish permission correctness or measure concurrent player sessions. Use `tools/Test.ps1 -Only safeguard` and `tools/Test.ps1 -Only integration -Filter Safeguard` for focused checks. Report any separate measurements of permission checks with the number of targets and whether the host adapter was enabled.

## Reading the numbers
A passing test returns nothing, so each benchmark also writes its numbers to the editor console as one
Info line starting with `[buildkit scale]`. To see them in the `Test.ps1` output instead, set
`BuildkitScale.Show` to `true` in `integration/Tests/BuildkitScale.csx` and run
`tools/Test.ps1 -Only integration -Scale -Filter Scale` (the benchmarks only run with `-Scale`): every benchmark then reports its numbers as a failure.
Set it back to `false` before committing.

The numbers below come from the harness editor in play mode on the development PC (scripts interpreted,
editor at below-normal priority), measured on 2026-12-19 after that day's Circuit hardening (fair chip
turns, work and time budgets), Blueprint's group-sliced paste reads and Stack's per-tick limits. Where a
number moved between three runs, the range is shown.

## Results

### Simulated 64-owner crowd (`BuildkitScaleCrowdTests`)

The default crowd size is 16. For a single acceptance attempt run `tools/Test.ps1 -Crowd64`.
The 64-owner fairness fixture runs in the ordinary integration suite.
The 64-owner crowd now runs once per invocation. Earlier results below include retries.
Only the default 16-owner crowd can still select the better of two attempts. A fresh script load
creates new chips in the running editor. It does not measure a fresh process or a live connection.

The scale test loads 2,560 gates and 128 chips, then runs sixteen 100-root pastes, sixteen
50-copy stacks, sixteen 20-wire bursts and sixteen Align moves. Undo starts after the build
requests finish. The harness measures timed fixed steps after each phase's warm-up and separately
logs burst submission and undo hand-over. Object counts are taken before undo using network
flags. Bandwidth, real connections, physics steps and frame pacing require a separate run.

The 2026-12-19 local run finished the build burst in 261 ticks, drained the undo queues in
100 ticks and completed the timeline in 424 ticks. All jobs finished, the queued roots were
removed, and the cleanup assertions passed. The passing attempt counted 11,463 network-eligible
objects just before undo, about 179 per simulated owner, including 512 holograms and zero
network-eligible grouping link objects.

| Measure | First attempt | Passing retry |
|---|---:|---:|
| Mean sampled fixed-step work | 8.56 ms | 8.53 ms |
| p99 sampled fixed-step work | 13.33 ms | 12.25 ms |
| Worst sampled fixed step | 22.98 ms | 13.87 ms |
| Sampled fixed steps above 20 ms | 2 of 344 | 0 of 344 |
| Burst submission | 118.21 ms | 14.52 ms |
| Undo storm hand-over | 119.55 ms | 88.35 ms |

The first attempt exceeded the fixture's 0.5% threshold for sampled fixed steps above 20 ms.
The retry passed the fixture's timing thresholds. Both attempts exceeded the plan's 8 ms
fixed-step target, and the same-step undo hand-over remains a stall. The measured hand-over
includes submitting all owners' removals synchronously. Scene counting overhead is tracked separately.
The 64-player performance gate and the manual local join check remain open.

The follow-up run required progress on all 64 busy chips and all 512 holograms. One attempt
counted only 504 holograms. The passing retry completed in 424 ticks with cleanup verified.
Across 344 samples the mean was 8.545 ms and p99 was 11.759 ms, with none above 20 ms.
The 20 steady samples averaged 7.28 ms. Undo submission took 85.787 ms, including 58.987 ms
for Circuit, 10.231 ms for Stack and 16.341 ms for Blueprint. These are simulated host timings.

The split timing run verified one real local gate undo against its exact history entry.
It took 0.247 ms. The following synthetic teardown submitted 2,560 gates, 800 stack copies
and 1,600 pasted roots directly to the removal queues in 101.852 ms. Together they took
102.100 ms. These timings do not establish how long a player undo of a large paste takes.
The main cost in a separate instrumented run was disabling roots. Destruction stays deferred
to keep every accepted removal inert immediately.

After the Blueprint sanitizer change, this 64-owner simulation averaged 7.195 ms across
335 sampled steps with a 9.132 ms p99. The six steady lanes charged 6.317 ms on average
and event lanes charged 0.034 ms. Charges can include work carried from outside a tick.
The benchmark logs each attempt and the persisted chip counters for missing holograms.
A passing retry does not rule out a first-turn timeout.

### 2000 wired gates (`BuildkitScaleCircuitTests`)
100 chains of 20 `gate.add` gates on bare owned objects (no model or physics, so the numbers are
Circuit's own), each gate's `A` wired from the previous gate's `Out` with `CircuitWiring.Link` (1900
wires, 3800 link objects). One owner.

| Measure | Measured | Budget |
|---|---|---|
| Build and wire 2000 gates | 180–230 ms | 2000 ms |
| Idle tick (`CircuitSystem.Step`, nothing changes), average of 20 | 0.30–0.39 ms (max 0.53) | 3 ms |
| Busy tick (every gate's free input changes, default budgets), average of 20 | 22.3–23.4 ms (max 41) | 150 ms |
| Evaluations per busy tick / components left waiting | 423–452 / about 1990 | not asserted |
| Ticks for the held-back work to settle after the last change | 5 (max 11.9 ms each) | at most 500, each under 150 ms |
| Remove all 2000 (`DestroyImmediate`, then `Prune`) | 24–26 ms | 300 ms |

An idle tick costs only what is active, so placed but idle gates cost almost nothing per tick (before
that day's Circuit changes the same idle tick took 7.5 ms). Without budgets a busy tick of all 2000
evaluations took 46–50 ms (about 23 µs per evaluation). Circuit's `MaxWorkMsPerOwnerPerTick` (8 ms) now
stops one owner after about 420–450 evaluations; the rest waits, and inputs that change again before their
turn are evaluated once. The busy tick above also includes the test's own 2000 input changes. Every
chain still ends with the full sum once the work settles.

### 200 busy chips (`BuildkitScaleChipTests`)
200 chips of one owner, each running a loop in its tick event. The loop length is calibrated at run time
(about 2.03 ops per loop turn) so one run spends 90% of a quota: first `SoftOpsPerTick` (about 449 ops,
which a chip may spend forever), then `OpsPerTick` (about 3600 ops, a burst). `TimePerRunMs` is raised
for the test so only the ops quotas and the shared time budgets are under test.

| Measure | Measured | Budget |
|---|---|---|
| Place and compile 200 chips (one compile, cached) | 295–330 ms | not asserted |
| Steady tick, average (ticks until every chip ran once) | 11.4–13.1 ms (max 18.5) | 100 ms |
| Steady turns per tick, time per run | 4.4–5.5 turns, 2.1–3.0 ms | not asserted |
| Burst tick, max of 20 | 15.3–24.5 ms (1 turn per tick, 14.6–18 ms per run) | 150 ms |
| Ticks until every chip had its first turn | 37–46 | at most one tick per chip |
| Runs per chip in that window | 1, or 1 to 2 | differ by at most one |
| No chip passes the hard quota or halts | holds | must hold |

Chips take turns within `OwnerTimePerTickMs` (8 ms; one owner here) and `ServerTimePerTickMs` (12 ms),
and a budget is checked before a run starts, so a tick is bounded by the budget plus one run (at most a
hard-quota run, about 15 ms here). Without those shared budgets the same work would cost about 420–600
ms per tick (steady) and 2.9–3.6 s per tick (burst): the per-chip quotas alone don't bound a server.

Turns are fair in latency too: within an owner the chips that waited longest go first, so each chip
runs about once every `Chips / TurnsPerTick` ticks (about 40 here, close to 0.6 s at 66 ticks per
second). Before that change a chip ran about 6 ticks in a row and then waited about 190 ticks.

### 500-prop paste (`BuildkitScaleBlueprintTests`)
A 25 × 20 grid of owned props (model, box collider, frozen body), copied with an area copy and pasted
through `BlueprintHost.Hooks().Paste`, then the scene's `BlueprintPasteDriver`s are ticked as the engine
does once per update until the paste is in.

| Measure | Measured | Budget |
|---|---|---|
| Area copy of 500 props (about 1.6 million characters) | 48–52 ms | 500 ms |
| Paste request (starts walking the blueprint for its groups; reads no object yet) | 34–35 ms | 300 ms |
| Objects read per tick | 16 (`PrepareObjectsPerTick`) | at most `PrepareObjectsPerTick` |
| Ticks spent walking and reading | 62 | not asserted |
| Walking and reading ticks, average / p95 / max | 6.7–7.0 / 8.6–9.5 / 20.5–22.2 ms | max 150 ms |
| Roots per tick once read | 4 (`PastePerTick`), 186 ticks in all | at most `PastePerTick` |
| Ticks after reading, average / p95 / max (the slowest left out) | 0.14 / 0.17–0.18 / 0.2 ms | max 10 ms |
| Slowest tick after reading (constraints switched on) | 1.5–1.6 ms | 50 ms |
| Whole paste, host time | 469–486 ms | 3000 ms |

Reading is sliced as well as bringing the roots in. The host reads (deserializes) a paste one group of
roots at a time: roots that refer to each other (welds, links, wires) are one group, read together so
their references resolve, and roots that share nothing are each their own group. `PrepareObjectsPerTick`
(16) caps what all pastes together read per tick, after the paste's first walk over the blueprint for its
groups, which uses the same budget. These 500 props share nothing, so no tick passes about 22 ms where
the same paste used to be read in one tick of about 350 ms (before Blueprint's group-sliced reads). A
single group bigger than the budget (500 welded props, say) is still read alone in its tick; that case
isn't benchmarked here.

### 20 stacks of 50 (`BuildkitScaleStackTests`)
20 sources, each with a queued `StackJob` of 50 chain-welded, no-collided, frozen copies (1000 copies,
about 2000 constraints), all in the queue at once as if 20 players started a stack in the same tick.
The harness has one connection, so every job is owned by it; each job is its own queue entry, which is
what `StackServerHost.Tick` hands its budget out over.

| Measure | Measured | Budget |
|---|---|---|
| Copies per tick | 32 (`SpawnsPerTickTotal`; `SpawnsPerTick` is 4 per stack) | at most the policy's cap |
| Ticks until every stack had placed a copy | 3 | within one round of the shared budget, plus one |
| Tick time, average / p95 / max | 2.5–3.3 / 4.6–4.8 / 5.5–22.5 ms | max 50 ms |
| Host time per copy (copy, weld and no-collide) | 0.08–0.11 ms | not asserted |
| All 20 stacks, host time | 82–106 ms over 32 ticks | 1000 ms |

The server-wide spawn budget keeps a tick at a few milliseconds however many players stack: 64 players
each stacking 50 take about 100 ticks (1.5 s) to finish, at the same cost per tick.

### Memory after create-and-clean cycles (`BuildkitScaleMemoryTests`)
Each cycle wires 300 gates in chains, runs 10 chips, stacks 50 welded copies, pastes a 100-prop
blueprint, ticks it all and cleans up the way the rigs do. After one warm-up cycle, three more cycles
run (about 165–170 ms each, 190–200 ms for the warm-up). Then 22 host collections (Circuit's live components,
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
- **Many owners.** The crowd tests use simulated owner IDs for scheduler fairness and a single
  local connection. Real per-player requests, replication and client load require real connections.
- **Physics and rendering.** Physics never steps inside a test, so the cost of simulating 1000 welded
  bodies, of pasted constraints settling, or of rendering wire beams and holograms isn't included.
- **Frame pacing.** The benchmarks call the tick functions directly, back to back, inside one frame.
  They measure host CPU per tick, not how ticks land on frames, garbage collection pauses or a fixed
  update that runs several ticks to catch up.
- **The machine.** Numbers depend on the PC and on what else runs; the budgets leave room for that.

## Shared change requests
None open. The earlier requests are done: Circuit gives chip turns to the chips that waited longest, and
Blueprint reads a paste one group of roots per budget, as the Chip and Blueprint sections above show.
