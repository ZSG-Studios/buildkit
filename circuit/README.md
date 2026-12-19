# Circuit

Wire gates, sensors, screens, controls and physics components together so they drive each other. Works with Sandbox's own wires: Circuit's number and on/off ports are ordinary Sandbox signal ports.

Part of [Buildkit](../README.md). Status: Phase 5 (core, tools, gates and the component catalogue) and Phase 4 (the Expression Chip; see [Docs/Plan.md](../Docs/Plan.md)).

## Tools
All of them (and the Expression Chip tool below) are in the toolgun's **Circuit** group.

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

## Components
Place them with the **Spawn** tool or from Sandbox's spawn menu (**Circuit** categories). Each is a small box; wire it like a gate. Every component and its ports is listed in [Docs/Architecture.md](Docs/Architecture.md#components).

- **Input:** Button (press with use; hold or toggle), Constant (a fixed number and text), Numpad input (a key of the seated player, or a numpad output on the same pad of yours), Numpad output (presses your numpad inputs without a wire), Pod controller (the keys, aim and driver of whoever sits in a seat on the contraption), Camera controller (while Activate is on, the seated player sees from it).
- **Display:** Lamp, Indicator (fades between two colours), Text screen, Console screen (scrolling lines), Digital screen (a grid of up to 32×32 pixels), Sound emitter.
- **Sensors:** GPS, Gyroscope, Speedometer, Ranger (a beam out of its face), Target finder (nearest player or prop).
- **Physics:** Forcer (pushes what its beam touches), Vector thruster, Hoverball controller (holds a height), Hydraulic controller (sets the length of Sandbox hydraulics, winches and muscles on the prop it's welded to), Weight, Weld latch (welds or no-collides what its beam touches).
- **Comms:** Wireless radio (four values on a numbered channel; yours only, unless shared with everyone), Data plug and socket (bring a plug to a socket to connect four values each way; Eject lets go).

The face of a component is the side facing away from the surface it was placed on: beams, screens and thrust use it.

## Expression Chip
The **Expression Chip** tool (`circuit_chip`) programs chips in a language that follows Wiremod's Expression 2. Its settings panel is the editor: write a program (or start from the Counter, Hologram Spinner or Chat Command sample), press **Check** to list problems with their lines (click one to jump to it), and **Save**/**Delete** named files in your library (`circuit/chips/` in your data folder; `lib/math` makes a folder). Saved files can be pulled into other programs with `#include "lib/math"`.

- Primary on a surface places a chip running the program; on one of your chips it uploads the program (wires whose port name and type still match stay connected).
- Secondary on a chip copies its program (and its included files) into the editor.
- Reload on a chip restarts it, clearing an error.

`@inputs`/`@outputs` become ports that wire like any gate; number ports also appear as Sandbox signals. A chip that runs too long, keeps too much data, recurses too deeply or calls `error()` halts and shows the reason in red above it; the server and other chips keep running. Checking, uploading and resetting more than a few times a second is refused ("Slow down"). `hideChat` only hides your own chat lines. The language guide, every function and every limit are in [Docs/Chip.md](Docs/Chip.md).

## With Sandbox wires
Number and on/off ports show up in Sandbox's own wiring, so you can drive a light, thruster or door from a gate, or feed a button into a gate, with the normal Sandbox link tool. The Circuit wire tool connects Circuit components to each other.

## Limits
Each component evaluates at most a few times per tick: a gate wired into itself carries on next tick instead of freezing the server. Each player can own at most 1000 Circuit components and place 10 a second and wire 30 a second through the Circuit tools; physics components push with at most 10000 units/s² × mass, beams reach at most 4096 units, and a sound emitter plays at most 4 sounds a second. Servers can change all of these (`CircuitPolicy`).

## Not automated
These need a person with mouse and keyboard in a real game:
- Wire tool input flow: picking, sprint multi-pick, port cycling, reload clear/unwire, hint text, the pending-wire lines.
- Wire beams drawing between components and following them as they move; beams on a client that joined later.
- Gate/Spawn tool: placing on props and the world, the placement ghost (shape, position and green/red tint), secondary copy, undo removes the gate, the catalogue sheet (search, categories, selection highlight, theme look).
- Inspect tool: status text, pinning across the map, the pin marker.
- Driving stock entities through Sandbox's link tool (thruster, light, door) and a button into a gate, in play.
- Clients: readouts and native outputs syncing to a second player; refusal messages appearing.
- Duplicator/save round trip of a wired contraption through Sandbox's UI.
- Tool RPC refusal `not_yours` (aiming at someone else's prop): the host has access to everything, so it can't be triggered in a single-player test.
- Components in play: pressing a Button with use; numpad keys, the pod controller and the camera view from a real seat (Sandbox's ControlSystem and camera events); lamps, indicators and screens drawing on clients; sound emitters being heard; forces, hoverballs, hydraulics, latches and plug welds behaving physically over time.
- Spawn-menu entries (`.sent`/`.prefab`): the harness mounts no addon, so they're only checked as valid JSON.
- Expression Chip editor: typing in the multi-line editor, the coloured view, the problems list and jumping to a line, the sample list, Save/Delete/New in the file library, and the tool's primary/secondary/reload input with real traces (the host halves of upload, check, copy and reset are tested).
- Chips in play: the red error label over a halted chip; `print` reaching the owner's chat and `hint` notices; real chat messages reaching `event chat` and `hideChat` hiding them (the host path is tested with direct calls); holograms drawing on clients; sounds being heard; `applyForce` moving props physically over time (the capped force is tested); chip native signals in Sandbox's link tool.
- Copying or uploading to someone else's chip (`not_yours`): the host has access to everything in a single-player test.
- A second player's chat reaching another player's chip (and not being hidden by it): a single-player test has one connection, so this is tested with a chip owned by nobody.
- Chips duplicated or saved through Sandbox's UI and pasted with Blueprint (cloning is tested).
