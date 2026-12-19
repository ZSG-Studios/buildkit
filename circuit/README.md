# Circuit

Wire gates, sensors, screens, controls and physics components together so they drive each other. Works with Sandbox's own wires: Circuit's number and on/off ports are ordinary Sandbox signal ports.

Part of [Buildkit](../README.md). Status: Phase 5 (core, tools, gates and the component catalogue) and Phase 4 (the Expression Chip; see [Docs/Plan.md](../Docs/Plan.md)).

## Tools
All of them are in the toolgun's **Circuit** group.

### Wire (`circuit_wire`)
| Input | Does |
|---|---|
| Primary | On an input: pick it (again: un-pick it). With inputs picked and sprint let go, on an output: wire every picked input to it |
| Sprint + Primary | Pick another input, to wire several at once |
| Secondary | Next port of the component you aim at; the hint shows the port and its kind |
| Reload | Clear your picks, or with nothing picked unwire the input you aim at |

An input takes one wire: wiring it again replaces the old wire. Kinds must match, except numbers and on/off, which convert (non-zero is on; on is 1). The crosshair turns red over a port that wouldn't fit or a component that isn't yours. Wires are drawn as lines and are saved, duplicated and undone with your contraption (one undo per click, however many inputs it wired).

### Gate (`circuit_gate`)
| Input | Does |
|---|---|
| Primary | Place the chosen gate on what you aim at: welded onto a prop, frozen on the world |
| Secondary | On a placed gate: copy its kind and settings, so the next one placed matches |

Choose the gate from the searchable list in the tool settings (the chosen one has the accent border and a check). A tinted ghost shows where it will go, red when it can't.

### Component (`circuit_spawn`)
| Input | Does |
|---|---|
| Primary | Place the chosen component on what you aim at: welded onto a prop, frozen on the world |
| Secondary | On a placed component: copy its kind and settings, so the next one placed matches |

The same as Gate, for everything in the Circuit catalogue.

### Inspect (`circuit_inspect`)
| Input | Does |
|---|---|
| Primary | Pin the component you aim at (again: unpin), so you can watch it from anywhere |
| Reload | Unpin (shown only while something is pinned) |

The status line shows the aimed (else the pinned) component's inputs and outputs live, for example `A = 1, B = 2 → Out = 3`. The pinned one is marked with an accent dot.

### Expression Chip (`circuit_chip`)
| Input | Does |
|---|---|
| Primary | On a surface: place a chip running the editor's program. On one of your chips: upload the program to it (wires whose port name and kind still match stay connected) |
| Secondary | On a chip: copy its program (and its included files) into the editor |
| Reload | On a chip: restart it, clearing an error |

The editor and the language are described below.

## Gates
Arithmetic, comparison, logic, memory (latch, toggle, counter), time (timer, pulse, delay), selection (if, select), trigonometry in degrees, vectors and angles, and text. See [Docs/Architecture.md](Docs/Architecture.md#gates) for every gate and its ports.

## Components
Place them with the **Component** tool or from Sandbox's spawn menu (**Circuit** categories). Each is a small box; wire it like a gate. Every component and its ports is listed in [Docs/Architecture.md](Docs/Architecture.md#components).

- **Input:** Button (press with use; hold or toggle), Constant (a fixed number and text), Numpad input (a key of the seated player, or a numpad output on the same pad of yours), Numpad output (presses your numpad inputs without a wire), Pod controller (the keys, aim and driver of whoever sits in a seat on the contraption), Camera controller (while Activate is on, the seated player sees from it).
- **Display:** Lamp, Indicator (fades between two colours), Text screen, Console screen (scrolling lines), Digital screen (a grid of up to 32×32 pixels), Sound emitter.
- **Sensors:** GPS, Gyroscope, Speedometer, Ranger (a beam out of its face), Target finder (nearest player or prop).
- **Physics:** Forcer (pushes what its beam touches, if it's yours or nobody's), Vector thruster, Hoverball controller (holds a height), Hydraulic controller (sets the length of Sandbox hydraulics, winches and muscles on the prop it's welded to), Weight, Weld latch (welds or no-collides what its beam touches, if it's yours or nobody's).
- **Comms:** Wireless radio (four values on a numbered channel; yours only, unless shared with everyone), Data plug and socket (bring a plug to a socket to connect four values each way; a socket only takes plugs that are yours or nobody's; Eject lets go).

The face of a component is the side facing away from the surface it was placed on: beams, screens and thrust use it.

## Expression Chip
The **Expression Chip** tool programs chips in a language that follows Wiremod's Expression 2. Its settings panel is the editor: write a program (or start from the Counter, Hologram Spinner or Chat Command sample), press **Check** to list problems with their lines (click one to jump to it), and **Save**/**Delete** named files in your library (`circuit/chips/` in your data folder; `lib/math` makes a folder). The open file has the accent border and a check in the list; a bad name or a missing file shows a red notice. Saved files can be pulled into other programs with `#include "lib/math"`.

`@inputs`/`@outputs` become ports that wire like any gate; number ports also appear as Sandbox signals. A chip that runs too long, keeps too much data, recurses too deeply or calls `error()` halts and shows the reason in red above it; the server and other chips keep running. Checking, uploading and resetting more than a few times a second is refused ("Slow down a little"). `hideChat` only hides your own chat lines. The language guide, every function and every limit are in [Docs/Chip.md](Docs/Chip.md).

## With Sandbox wires
Number and on/off ports show up in Sandbox's own wiring, so you can drive a light, thruster or door from a gate, or feed a button into a gate, with the normal Sandbox link tool. The Circuit wire tool connects Circuit components to each other.

## Limits
Each component evaluates at most a few times per tick: a gate wired into itself carries on next tick instead of freezing the server. Each player can own at most 1000 Circuit components and place 10 a second and wire (or unwire) 30 a second through the Circuit tools; physics components push with at most 10000 units/s² × mass, beams reach at most 4096 units, a sound emitter plays at most 4 sounds a second and all of one player's emitters together at most 20, and a target finder looks 10 times a second. Forcers, weld latches and data sockets only act on what their owner may touch: their own props, props nobody owns, never another player. Servers can change all of these (`CircuitPolicy`).

## Known limits
Accepted trade-offs, with the reason:
- **One wire per input.** Wiring an input again replaces its wire, as in Wiremod; to combine several sources, put a gate in between.
- **Inspect shows numbers and port ids only.** The tool's status line isn't translated, so it carries no component names (the aimed component is what you're looking at).
- **The chip editor has no in-place syntax colouring.** Scripts can't colour text inside a text entry, so the coloured view is a separate read-only panel under the editor.
- **Wire beams are plain lines** in the accent colour (a debug line), not wirebox's `wire.vpcf` rope: that effect uses the legacy particle system, which wirebox itself marks as broken. They may not show in every view mode.
- **The Circuit wire tool wires Circuit to Circuit only.** Scripts can't find stock components' signal ports (attribute reflection is blocked), so use Sandbox's own link tool between Circuit and stock entities; it works because Circuit's number and on/off ports are real signal ports.
- **Port values aren't saved.** After a duplicate, a save or a Blueprint paste, unwired inputs start at their defaults and wired inputs are pulled fresh from their sources.
- **Catalogue search matches English names.** Scripts can't translate text, so the search compares against the entries' phrase keys (spaces match underscores), not the translated titles.
- **Components placed from Sandbox's spawn menu** are owned and limited by Sandbox's own entity limits, not Circuit's per-player cap and spawn rate, which only the Circuit tools apply.
- **Secondary (copy settings) isn't rate limited.** It changes only your own tool, on your machine; nothing reaches the server until you place.
- **Chip memory counts a string each time it is stored.** Scripts can't tell one string object from an equal copy, so an array holding the same long string many times counts it many times; counting equal text once would let a chip keep many real copies. A legal chip that keeps one long string in thousands of slots can therefore reach `MaxChipMemoryCells`; server owners can raise that budget in `CircuitChipPolicy`. Data built and thrown away within one tick isn't counted by the memory budget (the size-based op costs and the per-tick ops quota limit it instead).
- **A target finder's outputs can be up to a tenth of a second old** (it looks 10 times a second, so many finders don't each run a physics query every tick).
- **Components nobody owns share one sound rate.** Sound emitters whose owner has left (or that were never owned) count together as one player for `SoundsPerPlayerPerSecond`, so between them they start at most 20 sounds a second. Giving each one its own window would let orphaned emitters escape the per-owner limit.
- **The chip memory walk's time isn't asserted by tests.** The walk after each run is timed into the tick's CPU time, so the soft time quota covers it, but how long it takes depends on the host; the tests check only that its timer is stopped afterwards.
- **Unused chip editor phrases.** `circuit.chip.editor.saved` and `circuit.chip.editor.deleted` are no longer shown (saving and deleting are silent) but stay in the phrase files, because released phrase keys stay stable.

## Not automated
These need a person with mouse and keyboard in a real game:
- Wire tool input flow: picking, sprint multi-pick, port cycling, reload clear/unwire, hint text (Next port only while aiming at a component), the pending-wire lines, the crosshair turning red over a port that doesn't fit or another player's component.
- A wire's link pair getting its owner before it is network spawned: the test sees both ends owned and enabled afterwards, but can't see the order (read `CircuitWireTool.Link`).
- Wire beams drawing between components and following them as they move; beams on a client that joined later.
- Gate/Component tool: placing on props and the world, the placement ghost (shape, position and green/red tint), secondary copy, undo removes the gate, the catalogue sheet (search, category headings, selection highlight, theme look), the tools' icons in the tool list.
- Inspect tool: status text, pinning across the map, the pin marker, the Unpin hint showing only while something is pinned.
- Driving stock entities through Sandbox's link tool (thruster, light, door) and a button into a gate, in play.
- Clients: readouts and native outputs syncing to a second player; refusal messages appearing.
- Duplicator/save round trip of a wired contraption through Sandbox's UI.
- Tool RPC refusal `not_yours` (aiming at someone else's prop): the host has access to everything, so it can't be triggered in a single-player test.
- Forcers, latches and sockets leaving a second player's props (and that player) alone: tested with a component nobody owns against a prop of yours, since the host has access to everything.
- Components in play: pressing a Button with use; numpad keys, the pod controller and the camera view from a real seat (Sandbox's ControlSystem and camera events); lamps, indicators and screens drawing on clients; sound emitters being heard; forces, hoverballs, hydraulics, latches and plug welds behaving physically over time.
- Spawn-menu entries (`.sent`/`.prefab`): the harness mounts no addon, so they're only checked as valid JSON.
- Expression Chip editor: typing in the multi-line editor, the coloured view, the problems list and jumping to a line, the sample list, Save/Delete/New in the file library (the open file's accent border and check, the red notice for a bad name or a missing file, the buttons' look), and the tool's primary/secondary/reload input with real traces and its Upload program / Place chip hint (the host halves of upload, check, copy and reset are tested).
- Chips in play: the red error label over a halted chip; `print` reaching the owner's chat and `hint` notices; real chat messages reaching `event chat` and `hideChat` hiding them (the host path is tested with direct calls); holograms drawing on clients; sounds being heard; `applyForce` moving props physically over time (the capped force is tested); chip native signals in Sandbox's link tool.
- Copying or uploading to someone else's chip (`not_yours`): the host has access to everything in a single-player test.
- A second player's chat reaching another player's chip (and not being hidden by it): a single-player test has one connection, so this is tested with a chip owned by nobody.
- Chips duplicated or saved through Sandbox's UI and pasted with Blueprint (cloning is tested).
