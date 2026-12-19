# Buildkit integration tests

Cross-addon play-mode tests. They load Circuit (with Chip), Blueprint, Stack and Align together with
`integration/Tests/*.csx` and check that the four addons work together. Nothing in this folder ships.

## Running
```
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Check.ps1 -Compile -Only integration
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test.ps1 -Only integration
```
Add `-Filter <substring>` to `Test.ps1` to run only some test classes.

## What is covered
| Test | Scenario |
|---|---|
| `BuildkitSmokeTests` | All four addons' host hooks are set when they're loaded together. |
| `BuildkitBlueprintCircuitTests` | Blueprint copies and pastes a contraption that mixes Circuit and stock Sandbox wires: a stock `ButtonEntity` feeds a Circuit AND gate (a stamped `ManualLink` pair and a `SignalConnection`), a Circuit constant feeds the other input, and AND drives a Circuit lamp and a stock `PointLightEntity`. The pasted wires (Circuit wires, their link pairs, stock connections and stamped pairs) point at the pasted objects, and every pasted root carries its own `Ownable` naming the paster (the pasted Circuit components report the same owner). Signals flow through the copy on its own, and the originals keep working. |
| `BuildkitBlueprintChipTests` | A wired chip goes through Blueprint: copy, chunked upload, paste. Its source and includes survive, it recompiles, re-declares its ports, keeps its wire, runs with `duped()` true and works independently of the original. A chip pasted while its owner is at `MaxChipsPerPlayer` keeps its program but doesn't start. |
| `BuildkitBlueprintLibraryTests` | A wired contraption (Circuit and stock wires) is copied, saved to the file library, dropped on the host, loaded from the file, uploaded and pasted. The copy's wires are remapped and it lights up by itself. |
| `BuildkitAlignCircuitTests` | Align moves and rotates props of a wired contraption through `AlignTool.RunAction`. The Circuit wire, its link pair and a stock wire stay attached and keep carrying values. Each player undo takes back one move, newest first. |
| `BuildkitStackBlueprintTests` | Stack makes chain-welded, no-collided copies, and Blueprint copies and pastes the stack. Every weld and no-collide comes back between the pasted props, turned on and owned by the paster, with the layout kept. A stack held together only by no-collides is still copied whole. |
| `BuildkitToolsTests` | All eight tools (`circuit_wire`, `circuit_inspect`, `circuit_spawn`, `circuit_gate`, `circuit_chip`, `blueprint`, `stack`, `align`) resolve through Sandbox's class-name lookup to the right `ToolMode`. Sandbox's toolgun builds each one exactly once, alongside its own tools (this caught the component tool going missing when the gate tool derived from it). Every phrase and refusal code an addon passes to the engine starts with that addon's own prefix. |
| `BuildkitPolicyTests` | With all four addons loaded, each one's limits still apply: Stack's per-stack limit, Blueprint's object limit, Circuit's wire limit and Align's move distance. Each refuses with its own code, and tightening one addon leaves the others unaffected. Circuit components pasted by Blueprint count toward the owner's Circuit cap. |
| `BuildkitUndoTests` | One player places a gate, wires two gates, stacks a prop, pastes a blueprint and moves a prop with Align, using each tool's host half. Each `Player.RunUndo` reverses exactly one of those actions, newest first, under that addon's undo name, and leaves every other action's objects alone. For the wire, the entry holds the target end of the link pair, and the test checks that the source end is tied to it both ways (see Known limits). |
| `BuildkitRigTests` | The rig's own cleanup: after an Align move lists an undo marker, `BuildkitRig.Clean` leaves no marker listed, no player in the index and no hidden `align undo` root in the scene, so later tests start from a clean Align state. |

### Scale benchmarks
The `BuildkitScale*Tests` build large scenes on the host, time the host's work and assert budgets several
times the measured numbers. They run only with `tools/Test.ps1 -Scale`. [Docs/Scale.md](Docs/Scale.md) has the scenarios, the measured numbers, the
budgets, how to print the numbers and what can't be measured here.

| Test | Scenario |
|---|---|
| `BuildkitScaleCircuitTests` | 2000 wired gates in 100 chains: building and wiring them, an idle `CircuitSystem` tick, busy ticks where every gate's free input changes under Circuit's work and time budgets, the held-back work settling to the full sums, and removing them. |
| `BuildkitScaleChipTests` | 200 chips of one owner, each spending just under the soft ops quota per run, then just under the hard quota. Ticks stay within the owner's and the server's chip time, no chip halts, every chip gets a turn, and until each has run the runs per chip differ by at most one. |
| `BuildkitScaleBlueprintTests` | A 500-prop area copy and paste: the copy, the paste request and every tick of the paste drivers, reading no more than `PrepareObjectsPerTick` objects and bringing in no more than `PastePerTick` roots per tick. |
| `BuildkitScaleStackTests` | 20 queued stacks of 50 welded, no-collided copies: per-tick copies stay within Stack's per-stack and server-wide spawn budgets, every stack gets its turn, and the tick time stays low. |
| `BuildkitScaleMemoryTests` | Four create-and-clean cycles of gates, chips, a stack and a paste: every host collection the addons keep, and the scene's live objects by name, are back where they were. |

`BuildkitScale` (stopwatches, number formatting and the console line) is a helper, not a test.

`BuildkitRig` (lanes of owned props, Circuit components and chips, Circuit and stock wires, and Blueprint's
copy, upload and paste hooks) and `BuildkitTestListener` (tool actions and undos) are test helpers, not
tests. The rig resets the Blueprint, Stack and Chip policies to their defaults, so values set on them
before the run don't survive it, and saves and restores only the Circuit and Align policy fields it
changes. Its `Clean()` also clears Align's undo index, which removes every undo marker and the hidden
`align undo` root, and removes any other `align_undo`-tagged root at the top of the scene (earlier script
reloads in the harness editor leave roots the index no longer knows). `BuildkitRigTests` checks that cleanup.

## Not automated
- Anything that waits for later frames. The tests run in a single frame, so physics never steps (they
  don't check that pasted welds hold bodies together, only that the joints are rebuilt and switched on), and
  `GameObject.Destroy` doesn't finish. After undoing a Circuit wire, the source end of its link pair
  disappears when the frame ends (Sandbox's `ManualLink.OnDestroy`), so the tests check the end the undo
  destroyed and the tie between the two ends that makes the engine take the other one.
- Engine-resolved text. The harness mounts no addon, so phrases can't be resolved in play mode. The tests
  only check that every phrase carries its own addon's prefix. The static part of `tools/Check.ps1`
  covers the rest: each `.lang` file's `@prefix` must be its own addon's (every key sits under that
  prefix, so keys can't collide across addons), and a top-level type name declared in two addons fails.
- Real input, wire beams, ghosts, sheets and second clients. See each addon's README.

## Known limits
- A Blueprint paste doesn't check Circuit's `MaxComponentsPerPlayer` beforehand. Like components placed
  from Sandbox's spawn menu, pasted components are limited by Sandbox's spawn rules (`ISpawnEvents`). They
  still belong to the paster and count toward the Circuit cap afterwards, so the next Circuit tool
  placement is refused.
- Pasted ownership is checked against the one connection the harness has. The originals and the copy
  both belong to the host, so the tests show that each pasted root gets an `Ownable` naming the paster,
  not that ownership changes hands between two players (that needs a second client).
- A Circuit wire's undo entry holds one end of its link pair. Sandbox's `ManualLink.OnDestroy` removes the
  other end when the frame ends, so for that frame the source end is still there, and the wire still
  reads as live (`GameObject.IsValid` stays true on an object `Destroy` has marked). The single-frame
  test checks the two-way tie before the undo, and after it that only the target end was in the entry and
  is marked destroyed, not the removal of the other end.
- The scale benchmarks run as one connection inside one frame, with no network session. They measure the
  host's CPU per tick, not bandwidth, snapshot sizes, physics, rendering or the managed heap (`GC` is
  unavailable to scripts, and nothing is collected within a frame), and they can't split per-owner
  budgets across real players. The memory benchmark checks the addons' host collections and the scene
  instead. See [Docs/Scale.md](Docs/Scale.md).
