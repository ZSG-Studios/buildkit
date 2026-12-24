# Fix swarm: why the tests passed while these were broken

From reading the tests on 2026-12-23. **None of the seven is reproduced in Play yet.** The numbers are those
of the fix list they came from.

## Common causes

- Tests call host methods or set values directly. Almost none press a game key, aim the player or let
  physics and frames run.
- UI tests build panels off screen and raise click events on the panel, so layout, overlap, hit testing
  and focus are never involved.
- A passing check often reads the code's own bookkeeping instead of what the player sees or what moved.
- The running editor keeps the test scripts it loaded at startup. Edited or new tests are ignored until
  Buildkit Play restarts, so a "pass" after an edit can be the old test.

## Per problem

| # | Existing coverage | What it never does | A real test must |
|---|---|---|---|
| 1 Debug ranges, trace | `CircuitRangeGuideTests` checks `Reach` and `Directional` numbers | Call `Draw`, check anything on screen, cover Target Finder line of sight | Hold Wire, aim at each tracing part, screenshot lines and spheres |
| 2 Turret in Circuit | `CircuitExtensionMenuTests` registers a made-up relay | Load the Kestrel bridge (`circuit_turret/CircuitBridge`), which Buildkit Play does not mount | Mount the turret addon, place it, aim Wire and Configure at it |
| 3 Chip ports | `CircuitChipPortTests` declares Number, Vector, Bool and String ports and wires them in code | Cover every type a script may want, or look at how Wire and the editor show ports | Upload through the editor, then read the ports on the Wire cards |
| 4 Labels | `CircuitLabelTests` checks the label string, cleaning and the Wire listing | Check that anything appears on or above the object | Name a part, put Wire away, screenshot the part |
| 5 Interact | `CircuitInputComponentTests` calls `Push` and `PressKey` | Press Use while looking at the part, or check the prompt | Aim the player, press `use`, screenshot the prompt, read the output |
| 6 Wire UI | `CircuitWireSheetControlTests` adds a disabled tool and a detached sheet; `CircuitWireOverlapTests` uses 3-unit colliders | Click through real layout, type in a field while the sheet refreshes, keep focus | Equip Wire, open the sheet, click and type by screen position on overlapped parts |
| 7 Force beam | `CircuitPhysicsComponentTests` calls `Push()` once on a gravity-free box and checks `LastForce` | Advance physics or check the box moved; try players, NPCs or an ordinary spawned prop | Place a forcer, spawn a prop through Sandbox, run frames, assert position changed |

## Input from scripts

`Input.SetAction( name, down )` is public. A first press from an editor script did not place a part
(the press was probably overwritten before the tool read it). Status is recorded here when it works.
