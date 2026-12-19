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
| `BuildkitBlueprintCircuitTests` | Blueprint copies and pastes a contraption that mixes Circuit and stock Sandbox wires: a stock `ButtonEntity` feeds a Circuit AND gate (a stamped `ManualLink` pair and a `SignalConnection`), a Circuit constant feeds the other input, and AND drives a Circuit lamp and a stock `PointLightEntity`. The pasted wires (Circuit wires, their link pairs, stock connections and stamped pairs) point at the pasted objects. Signals flow through the copy on its own, and the originals keep working. |
| `BuildkitBlueprintChipTests` | A wired chip goes through Blueprint: copy, chunked upload, paste. Its source and includes survive, it recompiles, re-declares its ports, keeps its wire, runs with `duped()` true and works independently of the original. A chip pasted while its owner is at `MaxChipsPerPlayer` keeps its program but doesn't start. |
| `BuildkitBlueprintLibraryTests` | A wired contraption (Circuit and stock wires) is copied, saved to the file library, dropped on the host, loaded from the file, uploaded and pasted. The copy's wires are remapped and it lights up by itself. |
| `BuildkitAlignCircuitTests` | Align moves and rotates props of a wired contraption through `AlignTool.RunAction`. The Circuit wire, its link pair and a stock wire stay attached and keep carrying values. Each player undo takes back one move, newest first. |
| `BuildkitStackBlueprintTests` | Stack makes chain-welded, no-collided copies, and Blueprint copies and pastes the stack. Every weld and no-collide comes back between the pasted props, turned on and owned by the paster, with the layout kept. A stack held together only by no-collides is still copied whole. |
| `BuildkitToolsTests` | All eight tools (`circuit_wire`, `circuit_inspect`, `circuit_spawn`, `circuit_gate`, `circuit_chip`, `blueprint`, `stack`, `align`) resolve through Sandbox's class-name lookup to the right `ToolMode`. Sandbox's toolgun builds each one exactly once, alongside its own tools. Every phrase and refusal code an addon passes to the engine starts with that addon's own prefix. |
| `BuildkitPolicyTests` | With all four addons loaded, each one's limits still apply: Stack's per-stack limit, Blueprint's object limit, Circuit's wire limit and Align's move distance. Each refuses with its own code, and tightening one addon leaves the others unaffected. Circuit components pasted by Blueprint count toward the owner's Circuit cap. |
| `BuildkitUndoTests` | One player places a gate, wires two gates, stacks a prop, pastes a blueprint and moves a prop with Align, using each tool's host half. Each `Player.RunUndo` reverses exactly one of those actions, newest first, under that addon's undo name, and leaves every other action's objects alone. |

`BuildkitRig` (lanes of owned props, Circuit components and chips, Circuit and stock wires, and Blueprint's
copy, upload and paste hooks) and `BuildkitTestListener` (tool actions and undos) are test helpers, not
tests.

## Not automated
- Anything that waits for later frames. The tests run in a single frame, so physics never steps (they
  don't check that pasted welds hold bodies together, only that the joints are rebuilt and switched on), and
  `GameObject.Destroy` doesn't finish. After undoing a Circuit wire, the source end of its link pair
  disappears when the frame ends (Sandbox's `ManualLink.OnDestroy`), so the tests check only the end the
  undo destroyed.
- Engine-resolved text. The harness mounts no addon, so phrases can't be resolved in play mode. The tests
  only check that every phrase carries its own addon's prefix. Checked by hand once (offline): the four
  `.lang` files have distinct `@prefix` values, and there are no duplicate keys or top-level type names
  across the addons. The compile already rejects duplicate type names.
- Real input, wire beams, ghosts, sheets and second clients. See each addon's README.

## Known limits
- Sandbox's toolgun can leave out Circuit's component tool (`circuit_spawn`). `Toolgun.CreateToolComponents`
  skips a type when `Components.Get( type )` already finds a component, and that also matches derived
  types. `CircuitGateTool` derives from `CircuitSpawnTool`, so if the type library lists the gate tool
  first, the component tool isn't built until the player selects it (`SetToolMode` then creates it).
  Seen in a fresh harness editor: the toolgun had 7 of our 8 tools. `BuildkitToolsTests` accepts either
  outcome for that tool only. The fix belongs to Circuit (see the integration report).
- A Blueprint paste doesn't check Circuit's `MaxComponentsPerPlayer` beforehand. Like components placed
  from Sandbox's spawn menu, pasted components are limited by Sandbox's spawn rules (`ISpawnEvents`). They
  still belong to the paster and count toward the Circuit cap afterwards, so the next Circuit tool
  placement is refused.
