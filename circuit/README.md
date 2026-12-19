# Circuit

Wire components together (gates now; sensors, screens and controls later) so they drive each other. Works with Sandbox's own wires: Circuit's number and on/off ports are ordinary Sandbox signal ports.

Part of [Buildkit](../README.md). Status: Phase 2 (core, tools and the first gate set). Chip and the component catalogue come later (see [Docs/Plan.md](../Docs/Plan.md)).

## Tools
All four are in the toolgun's **Circuit** group.

**Gate** (`circuit_gate`) places a gate. Pick it from the searchable list in the tool settings. Primary places it on what you aim at: on a prop it is welded on, on the world it is frozen in place. Secondary on a placed gate copies it (with its settings) so the next placement matches.

**Spawn** (`circuit_spawn`) is the same, for everything in the Circuit catalogue.

**Wire** (`circuit_wire`) connects an output to inputs.
1. Aim at a component. Secondary cycles through its ports; the hint shows the port and its kind.
2. Primary on an input picks it. Hold sprint and keep picking to wire several inputs at once (primary again on a picked input un-picks it).
3. Let go of sprint, aim at the source, cycle to its output and press primary. Every picked input is wired to it.
4. Reload clears your picks, or with nothing picked unwires the input you're aiming at.

An input takes one wire: wiring it again replaces the old wire. Kinds must match, except numbers and on/off, which convert (non-zero is on; on is 1). Wires are drawn as lines and are saved, duplicated and undone with your contraption.

**Inspect** (`circuit_inspect`) shows a component's inputs and outputs live, for example `A = 1, B = 2 → Out = 3`. Primary pins one so you can watch it from anywhere; reload unpins.

## Gates
Arithmetic, comparison, logic, memory (latch, toggle, counter), time (timer, pulse, delay), selection (if, select), trigonometry in degrees, vectors and angles, and text. See [Docs/Architecture.md](Docs/Architecture.md#gates) for every gate and its ports.

## With Sandbox wires
Number and on/off ports show up in Sandbox's own wiring, so you can drive a light, thruster or door from a gate, or feed a button into a gate, with the normal Sandbox link tool. The Circuit wire tool connects Circuit components to each other.

## Limits
Each component evaluates at most a few times per tick: a gate wired into itself carries on next tick instead of freezing the server. Servers can change the wire limit per component and the other limits (`CircuitPolicy`).

## Not automated
These need a person with mouse and keyboard in a real game:
- Wire tool input flow: picking, sprint multi-pick, port cycling, reload clear/unwire, hint text, the pending-wire lines.
- Wire beams drawing between components and following them as they move; beams on a client that joined later.
- Gate/Spawn tool: placing on props and the world, the ghost-free placement position, secondary copy, undo removes the gate, the catalogue sheet (search, categories, selection highlight, theme look).
- Inspect tool: status text, pinning across the map, the pin marker.
- Driving stock entities through Sandbox's link tool (thruster, light, door) and a button into a gate, in play.
- Clients: readouts and native outputs syncing to a second player; refusal messages appearing.
- Duplicator/save round trip of a wired contraption through Sandbox's UI.
