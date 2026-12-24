# Buildkit integration tests

Buildkit Play loads Circuit (including Chip), Blueprint, Stack, Align, Access, Safeguard, Sign and Surface together. The cross-addon fixtures in `integration/Tests/` stay out of the Workshop packages. Sign and Surface have no cross-addon tests yet.

## Running
Run from the repository root with the saved, stopped `testing_scene` in the shared Buildkit Play editor. Run each command separately and wait for cleanup before the next.

```powershell
pwsh -NoProfile -File tools/Check.ps1 -Compile
pwsh -NoProfile -File tools/Test.ps1 -Only integration
pwsh -NoProfile -File tools/Test-Edges.ps1
```

Use `-Filter <substring>` with `Test.ps1` to select classes. The separate [edge runner](../tools/Test-Edges.ps1) requires 23 successful scenarios. It covers grouping, permissions, chip limits, partial pastes, Stack and Align, combined signals, multi-button doors, editing, camera standby, camera lenses, held props, bulk removal and game restrictions. It also checks for unexpected console messages and verifies that Play stopped cleanly.

## What is covered
The main fixtures are below; the rest are in [Tests/](Tests).

| Test | Scenario |
|---|---|
| `BuildkitSmokeTests` | Host hooks are installed for Circuit, Blueprint, Stack and Align. |
| `BuildkitAccessTests` | Checks fitted-door ownership and hardware categories through the optional Circuit provider. |
| `BuildkitTabletViewerTests` | Verifies owner-only camera discovery, labels, page boundaries and loss of a live feed. |
| `BuildkitGameItemsTests` | Checks that Circuit catalog exclusions also block saved and nested Blueprint components and that the test restores the original catalog. |
| `BuildkitCombinedWireTests` | Pastes two sources feeding one input and a separate branch. Checks independent signals and refusal of malformed wire data before spawning. |
| `BuildkitUndoSliceTests` | Reverses three grouped wires, a 50-copy stack and a 200-root paste in one player history. Checks immediate deactivation and bounded cleanup. |
| `BuildkitSafeguardBridgeTests`, `BuildkitSafeguardTests` | Check the optional host permission bridge and the effects of Safeguard on building actions. |
| `BuildkitBlueprintCircuitTests` | Blueprint copies and pastes a contraption that mixes Circuit and stock Sandbox wires: a stock `ButtonEntity` feeds a Circuit AND gate (a stamped `ManualLink` pair and a `SignalConnection`), a Circuit constant feeds the other input, and AND drives a Circuit lamp and a stock `PointLightEntity`. The pasted wires (Circuit wires, their link pairs, stock connections and stamped pairs) point at the pasted objects, and every pasted root carries its own `Ownable` naming the paster (the pasted Circuit components report the same owner). Signals flow through the copy on its own, and the originals keep working. |
| `BuildkitBlueprintChipTests` | A wired chip goes through Blueprint: copy, chunked upload, paste. Its source and includes survive, it recompiles, re-declares its ports, keeps its wire, runs with `duped()` true and works independently of the original. A chip pasted while its owner is at `MaxChipsPerPlayer` keeps its program but doesn't start. |
| `BuildkitBlueprintLibraryTests` | A wired contraption (Circuit and stock wires) is copied, saved to the file library, dropped on the host, loaded from the file, uploaded and pasted. The copy's wires are remapped and it lights up by itself. |
| `BuildkitAlignCircuitTests` | Align moves and rotates props of a wired contraption through `AlignTool.RunAction`. The Circuit wire, its link pair and a stock wire stay attached and keep carrying values. Each player undo takes back one move, newest first. |
| `BuildkitStackBlueprintTests` | Stack makes chain-welded, no-collided copies, and Blueprint copies and pastes the stack. Every weld and no-collide comes back between the pasted props, turned on and owned by the paster, with the layout kept. A stack held together only by no-collides is still copied whole. |
| `BuildkitToolsTests` | The toolgun holds each of the eight tools once (`circuit_wire`, `circuit_door`, `circuit_spawn`, `circuit_gate`, `circuit_chip`, `blueprint`, `stack`, `align`). Component and Gate remain independent tool types. The former hidden `circuit_place` base must not resolve. Check actual menu visibility in a game session because scripts cannot read the hidden-tool attribute. Phrases and refusals use each addon's own prefix. |
| `BuildkitPolicyTests` | Each tested tool keeps its own limits: Stack's per-stack limit, Blueprint's object limit, Circuit's wire limit and Align's move distance. Each refuses with its own code, and tightening one addon leaves the others unaffected. Circuit components pasted by Blueprint count toward the owner's Circuit cap. |
| `BuildkitUndoTests` | One player places a gate, wires two gates, stacks a prop, pastes a blueprint and moves a prop with Align, using each tool's host half. Each `Player.RunUndo` reverses exactly one of those actions, newest first, under that addon's undo name, and leaves every other action's objects alone. Wire undo removes the hidden token and connection while keeping both gates. |
| `BuildkitRigTests` | The rig's own cleanup: after an Align move lists an undo marker, `BuildkitRig.Clean` leaves no marker listed, no player in the index and no hidden `align undo` root in the scene, so later tests start from a clean Align state. |

### Scale benchmarks
Run `tools/Test.ps1 -Only integration -Scale -Filter Scale` for the benchmarks with the default 16-owner crowd. Run `tools/Test.ps1 -Crowd64` separately for one strict 64-owner attempt. Do not combine that switch with `-Scale`, `-Only` or `-Filter`. See [Scale](Docs/Scale.md) for metrics and interpretation.

| Test | Scenario |
|---|---|
| `BuildkitScaleCrowdTests` | Measures mixed work across simulated owners. Only the default 16-owner case permits one retry. |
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

### Multiplayer display checks for an authorized session

1. Have a builder wire a text screen, digital screen, lamp and indicator. Change the text,
   draw an asymmetric pattern, switch the lamp and vary the indicator level. Have an observer
   check the values, pixel orientation, colours, text size, picture width and light radius.
2. Change the appearance settings while the signals stay constant. Have the observer reconnect
   and approach the displays without another signal change. Confirm that the latest state appears.
3. Move and rotate the display with Align, then undo both actions. Change its input after each
   action. Check that both players see the updates and no labels remain at old positions.
4. Copy the wired assembly with Blueprint and paste it nearby. Change each assembly's input
   separately. Confirm that only its own outputs change for both players. Undo the paste and
   verify that the original still works.

## Known limits
- A Blueprint paste doesn't check Circuit's `MaxComponentsPerPlayer` beforehand.
  Sandbox applies its spawn rules to pasted components (`ISpawnEvents`). They
  still belong to the paster and count toward the Circuit cap afterwards, so the next Circuit tool
  placement is refused if it would exceed the cap.
- Pasted ownership is checked against the one connection the harness has. The originals and the copy
  both belong to the host, so the tests show that each pasted root gets an `Ownable` naming the paster,
  not that ownership changes hands between two players (that needs a second client).
- The benchmarks simulate work on a single host connection. The runner can yield between fixtures. They measure the
  host's CPU per tick, not bandwidth, snapshot sizes, physics, rendering or the managed heap (`GC` is
  unavailable to scripts, and nothing is collected within a frame), and they can't split per-owner
  budgets across real players. The memory benchmark checks the addons' host collections and the scene
  instead. See [Docs/Scale.md](Docs/Scale.md).
