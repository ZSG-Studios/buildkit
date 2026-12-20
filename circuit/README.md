# Circuit

Wire gates, sensors, screens, controls and physics components together so they drive each other. Works with Sandbox's own wires: Circuit's number and on/off ports are ordinary Sandbox signal ports.

Part of [Buildkit](../README.md). Status: Phase 5 (core, tools, gates and the component catalogue) and Phase 4 (the Expression Chip; see [Docs/Plan.md](../Docs/Plan.md)).

## Where to find it
Open **Q → Tools → Circuit**. Choose **Gate** for logic and maths, or **Component** for controls, displays, sensors, physics parts, communications and Chip. Search the list, select a row, close the menu and left-click a surface. Choose **Wire** to connect two labelled ports.

Circuit is an addon for Sandbox: it loads only in a Sandbox game that has the addon. The tools are in the spawn menu (**Q**), **Tools** tab, **Circuit** group: Wire, Gate, Inspect, Component and Chip. Locally, `tools/Open-Play.ps1` from the repository opens Buildkit Play with all four addons. On a server, the server must run the addon. Every tool shows its panel in the tool settings: Wire's lists the three steps of wiring and the aimed part's ports, Inspect's lists the shown part's ports and their live values.

## Tools
All of them are in the toolgun's **Circuit** group.

### Wire (`circuit_wire`)
Wiring is three steps: aim at a part to see its ports, click one port, click the port on the other end.

| Input | Does |
|---|---|
| Primary | Click a port to start a wire from it; click a port on the other end to finish. Output first or input first, both work |
| Secondary | On a port that has wires: unwire it — an output takes every wire it fed off in one click |
| Reload | While a wire is being made: cancel it |

The part under the crosshair shows every port as a labelled marker: inputs in one row, outputs in another above it, each named and coloured by the kind of value it carries (blue numbers, green on/off, and so on), with a dot under the ports that already have wires. While a wire is being made, a line runs from its port to your crosshair and the ports that would take the other end glow green; the crosshair turns red over ports that wouldn't. Aiming at a wired port lists where its wires go ("A ← Button/Out") in the status line and in the tool's pane. Clicking the port a wire starts on again cancels it, as does reload. An input takes one wire: wiring it again replaces the old wire. Kinds must match, except numbers and on/off, which convert (non-zero is on; on is 1). Turn off "Show port names" to show coloured dots without labels. Wires are drawn as lines and are saved, duplicated and undone with your contraption (one undo per wire).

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

Component lists the 27 non-gate parts. Gate lists the 65 gates. Expression Chip also has its own programming tool.

### Inspect (`circuit_inspect`)
| Input | Does |
|---|---|
| Primary | Pin the component you aim at (again: unpin), so you can watch it from anywhere |
| Reload | Unpin (shown only while something is pinned) |

The status line shows the aimed (else the pinned) component's inputs and outputs live, for example `A = 1, B = 2 → Out = 3`. The pinned one is marked with an accent dot. The tool's pane lists the same ports with their values, one row each; "Follow the aimed part" (on) keeps it on what you aim at, off pins it to the pinned component.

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
Choose a part in the **Component** or **Gate** tool settings, then click a surface to place it. Circuit parts have no direct entries in **Entities**. See [What parts look like](#what-parts-look-like) and [Components and their ports](Docs/Architecture.md#components).

- **Input:** Button (press with use; hold or toggle), Constant (a fixed number and text), Numpad input (a key of the seated player, or a numpad output on the same pad of yours), Numpad output (presses your numpad inputs without a wire), Pod controller (the keys, aim and driver of whoever sits in a seat on the contraption), Camera controller (while Activate is on, the seated player sees from it).
- **Display:** Lamp, Indicator (fades between two colours), Text screen, Console screen (scrolling lines), Digital screen (a grid of up to 32×32 pixels), Sound emitter.
- **Sensors:** GPS, Gyroscope, Speedometer, Ranger (a beam out of its face), Target finder (nearest player or prop).
- **Physics:** Forcer (pushes what its beam touches, if it's yours or nobody's), Vector thruster, Hoverball controller (holds a height), Hydraulic controller (sets the length of Sandbox hydraulics, winches and muscles on the prop it's welded to), Weight, Weld latch (welds or no-collides what its beam touches, if it's yours or nobody's).
- **Comms:** Wireless radio (four values on a numbered channel; yours only, unless shared with everyone), Data plug and socket (bring a plug to a socket to connect four values each way; a socket only takes plugs that are yours or nobody's; Eject lets go).

The face of a component is the side facing away from the surface it was placed on: beams, screens and thrust use it.

## What parts look like
Every part is shaped like what it is, coloured, and carries its name on its face, so a board can be read without the inspect tool. One table (`CircuitLooks`) decides it, and the placement ghost shows the part's own look before you place it.

- **Gates** are flat chips, coloured by family: arithmetic blue, comparison orange, logic green, memory purple, time yellow, selection teal, trigonometry pink, vectors cyan, text sand — the gate's name is on the chip.
- **Screens** are monitors with a lit face: the text screen shows its text white on black, the console screen shows its lines as a green terminal, and the digital screen glows amber with its pixels over it.
- **Light:** the lamp is a bulb that glows in its colour while On is wired on (a real light, up to one per part); the indicator is a small dome that fades between its off and on colours.
- **Controls:** the button is a box with a red cap; constant and the numpads are keypads; the pod controller and camera are bigger bodies (the camera wears a camera shape).
- **Sensors and physics** are small instruments in their own colours (GPS and target finder are spheres, the ranger is a thin wand, the thruster is a long block, the hoverball is a red ball, the weight a heavy slab, and so on).
- **Comms:** the radio is a slim body that stands off the wall like a mast; the plug is small and bright amber, the socket flat and dark amber, so a pair is easy to spot.

Names and screen text are drawn by one pool of at most 48 text panels shared over everything within about 12 metres of your view, so a map full of parts costs no more than a handful of panels; beyond that distance parts keep their shape and colour, and screens keep their face. One model renderer and at most one light per part — nothing extra is networked per part: the look rides the part's own saved, networked state, so dupes, saves and late joiners all see it.

## Expression Chip
The **Expression Chip** tool programs chips in a language that follows Wiremod's Expression 2. The editor highlights code as you type. Click a suggestion to complete a name or insert a function call. Lexer errors appear locally. Use **Check** for full host diagnostics. To get started, write a program (or start from the Counter, Hologram Spinner or Chat Command sample), press **Check** to list problems with their lines (click one to jump to it), and **Save**/**Delete** named files in your library (`circuit/chips/` in your data folder; `lib/math` makes a folder). The open file has the accent border and a check in the list; a bad name or a missing file shows a red notice. Saved files can be pulled into other programs with `#include "lib/math"`.

`@inputs`/`@outputs` become ports that wire like any gate; number ports also appear as Sandbox signals. A chip that runs too long, keeps too much data, recurses too deeply or calls `error()` halts and shows the reason in red above it; the server and other chips keep running. Checking, uploading and resetting more than a few times a second is refused ("Slow down a little"). `hideChat` only hides your own chat lines. The language guide, every function and every limit are in [Docs/Chip.md](Docs/Chip.md).

## With Sandbox wires
Number and on/off ports show up in Sandbox's own wiring, so you can drive a light, thruster or door from a gate, or feed a button into a gate, with the normal Sandbox link tool. The Circuit wire tool connects Circuit components to each other.

## Performance and limits
Circuit is built for busy servers (64 players and more, each with wired contraptions and chips). Every component evaluates at most a few times per tick, so a gate wired into itself carries on next tick instead of freezing the server, and each per-tick pass costs only what is active: idle gates, unlinked outputs and idle chips cost nothing per tick. Forcers, weld latches and data sockets only act on what their owner may touch: their own props, props nobody owns, never another player.

Every budget below is in the policy objects (`CircuitPolicy`, its `Components`, and `CircuitChipPolicy`), so a server (DarkRP Next, for example) can tune it; 0 turns a budget off where noted.

**Time lanes.** All of Buildkit shares 8 ms of host time per fixed step, 40% of a 20 ms step at the default 50 Hz, so the game keeps the rest. Besides the lanes, gate evaluations that a player's action, a stock input or a paste sets off between two steps settle at once up to their own server-wide allowance, `MaxWorkMsBetweenSteps` (8 ms per step interval), and that time is charged to the next step's gate lane (at most one full lane), so a busy frame is followed by a lighter step. Circuit's share is split into lanes, each a time budget per step; a lane always admits the one item it started, so a step spends at most its lane plus one item, and what doesn't fit carries on next step:

| Lane | Default | Work in it |
|---|---|---|
| `MaxWorkMsPerTick` (gates) | 2 ms | gate evaluations and the tidy-up sweeps (dead wires, owner changes, departed and inert components); evaluation time spent between steps (a wire made, a paste, a stock Sandbox input) is carried into the next step, up to one full lane |
| `ServerTimePerTickMs` (chips) | 2.5 ms | every chip run: turns, input, chat and start runs |
| `RemovedEventMsPerTick` (chip `removed` events) | 2 ms | chips' `removed` events when many chips go at once |
| `RemovalMsPerTick` (removal) | 0.5 ms | destroying a chip's holograms past `ImmediateRoots` (8), at most `RemoveObjectsPerTick` (64) objects a step; skipped on catch-up steps |
| `GroupMsPerTick` / `GroupChecksPerTick` (grouping) | 0.25 ms / 32 checks | joining wired roots with at most one ManualLink pair per root pair (making a pair, the sweep's grouping repair, releasing pairs whose last wire went); runs on catch-up steps too |
| `MigrationMsPerTick` / `MigrationsPerTick` (migration, a Bulk lane) | 0.5 ms / 32 wires | converting legacy per-wire link pairs to data wires; skipped on catch-up steps |

These are the 64-player defaults. Before them a single step could spend 20 ms on gates, 12 ms on chips and any amount on `removed` events; a host with fewer players can raise them in the policy (the old values are in the table below).

| Budget | Default | Per | Protects |
|---|---|---|---|
| `MaxComponentsPerPlayer` | 1000 | player | object count from one player (components that arrive past it by paste, dupe or an owner change stay inert) |
| `MaxComponentsTotal` | 0 (off) | server | object count on the server (the same: newcomers past it stay inert) |
| `SpawnsPerSecond` / `LinksPerSecond` | 10 / 30 | player | spawn and wire spam |
| `MaxWiresPerComponent` / `MaxWiresPerPlayer` | 64 / 2000 | component / player | the joiner snapshot and per-player counts (a wire is data; the group pairs joining roots are at most one per root pair) |
| `MaxEvaluationsPerTick` | 4 | component | feedback loops |
| `MaxWorkPerTick` | 4000 | server | evaluations per tick (about 90 ms at 23 µs each; the time budgets below are the real ceiling) |
| `MaxWorkPerOwnerPerTick` | 2000 | player | one player's busy circuits starving everyone else's (owners are served in turn) |
| `MaxWorkMsPerOwnerPerTick` / `MaxWorkMsPerTick` | 1 / 2 (were 8 / 20) | player / server | host time spent evaluating gates per tick, timed as they run (chips have their own time budgets); the rest waits a tick |
| `MaxWorkMsBetweenSteps` | 8 | server | gate evaluations a player's action, a stock input or a paste sets off between two steps: they settle at once up to this, the rest wait for the step, and the time is charged to the next step's gate lane |
| `RemovalMsPerTick` / `RemoveObjectsPerTick` / `ImmediateRoots` | 0.5 / 64 / 8 | server | destroying many holograms at once: up to `ImmediateRoots` go at once, the rest are taken (no longer counted, found or usable as targets) and destroyed in the removal lane |
| `PruneComponentsPerTick` | 64 | server | the tidy-up sweep's cost per tick |
| `ReadoutEveryTicks` / `MaxReadoutChars` | 5 / 256 | watcher | readout traffic: only a player aiming the inspect or wire tool at a component gets its readout |
| `ReadoutWatchesPerSecond` | 10 | player | watch-request spam |
| `PhysicsQueriesPerOwnerPerTick` / `PhysicsQueriesPerTick` | 64 / 512 | player / server | traces and sphere queries (rangers, forcers, finders, chip finds) |
| `RangerTracesPerSecond` | 20 | ranger | traces from one ranger |
| `FinderScansPerSecond` / `FinderMaxRange` | 10 / 2048 | finder | sphere queries and how much they touch |
| `SocketScansPerSecond` | 4 | socket | plug searches |
| `SoundsPerSecond` / `SoundsPerPlayerPerSecond` / `SoundsPerSecondTotal` | 4 / 20 / 200 | emitter / player / server | sound broadcasts (chip sounds share the player's and server's windows) |
| `ScreenUpdatesPerSecond` | 8 | screen | screen traffic: changes in between are batched |
| `IndicatorUpdatesPerSecond` | 10 | lamp / indicator | look traffic: level and colour are rounded to 8 bits and sent at most this often on average, with a burst of as many (they share the screens' `DisplayCharsPerPlayerPerSecond`, 4 a send) |
| `MaxMembersPerChannel` | 64 | channel | wireless fan-out: one send reaches at most this many components; more radios wait, silent, until a member leaves |
| `DisplayCharsPerPlayerPerSecond` | 32768 | player | text and picture traffic from all of one player's screens |
| `MaxPressDistance` / `PressesPerSecond` | 200 / 10 | player | pressing other players' buttons from afar or in a loop |
| `MaxAcceleration`, `MaxRange`, `MaxHoverSpeed`, `MaxCameraDistance` | 10000, 4096, 1000, 4096 | component | physics and reach |
| `MaxChipsPerPlayer` | 32 | player | chips |
| `OpsPerTick` / `SoftOpsPerTick` / `OpsBurst` | 1200 (was 4000) / 500 / 20000 | chip | interpreted work per tick and on average |
| `TimePerRunMs` / `SoftTimePerTickMs` / `TimeBurstMs` | 5 (was 12) / 8 / 1000 | chip | CPU time per run (the one run the chip lane always admits, so a step's chip time is at most `ServerTimePerTickMs` plus this) and on average |
| `OwnerTimePerTickMs` | 1 (was 8) | player | CPU time of all of one player's chips per tick (applied as set; chat runs, input runs, turns and pasted chips' starts all count) |
| `ServerTimePerTickMs` | 2.5 (was 12) | server | CPU time of every chip per tick (applied as set); chips take turns across owners in a ring that starts each step with the owner after the last one served, and within an owner the least recently run go first |
| `RemovedEventMsPerTick` | 2 | server | chips' `removed` events per step: once spent, the rest of that step's removed chips skip their event |
| `CompilesPerSecond` | 4 | player | compiles from the tool, scripted `reset()` and chips that arrive with a program (paste, dupe, load; a cached program is free) |
| `CompileCacheEntries` | 64 | server | recompiling the same program (pasting many copies compiles once) |
| `ChatRunsPerSpeakerPerSecond` | 2 | speaker | chat spam running other players' chips |
| `MaxHologramsPerChip` / `MaxHologramsPerPlayer` / `MaxHologramsTotal` | 64 / 128 / 4096 | chip / player / server | networked hologram objects |
| `HologramModelLoadsPerTick` / `HologramModelLoadsPerPlayerPerTick` / `HologramModelLoadsServerPerTick` | 4 / 8 / 32 | chip / player / server | model loads |
| `FindsPerSecond`, `MaxFindRange`, `MaxFindResults` | 10, 4096, 64 | chip | find queries (they also use the physics query budget) |
| `MaxChipMemoryCells`, `MaxTimers`, `PrintsPerSecond` | 131072, 32, 4 | chip | memory, timers and chat output |

Measured in the play-mode tests (one machine, scripts interpreted): an idle tick with about 520 live gates costs 0.26 ms (1.9 ms when every component is swept every tick); 100 idle chips add almost nothing once they sleep (0.17 ms per tick including the sweep, 0.75 ms before chips slept); detaching 200 components costs about 1–2 ms; compiling a small program costs about 0.25–0.6 ms and a cache hit 0.02 ms. The integration scale test's 2000 wired gates tick idle in about 0.4 ms.

With the lanes (same machine): 2000 gates all changing at once settle over 27–79 steps with no step over 2.05 ms of gate time (the largest single item 0.12–0.34 ms), where before one step took up to its old 20 ms budget; 64 chips with a costly `removed` event removed in one call cost 3.1–4.6 ms instead of 60–87 ms (2 events ran, 62 skipped); a 64-member wireless channel emptying at once makes 0 deliveries (nobody is left to reset), where each leaver used to send a reset to every remaining member (about 2000 sends).

**Wires are data.** A wire used to be three networked objects: a `circuit_link` under each root and a beam. Now it is a record on the target component (delivered on the host, drawn on clients from the synced source list), and two wired roots share at most one unnetworked `ManualLink` pair — and only when joints don't already join them. 1,900 wires used to be about 3,800 extra networked link objects plus 1,900 beam components; now they are none of those, with at most one pair (two small unnetworked objects) per root pair — 10 cross-contraption wires make at most 20 pair objects — unnetworked ones, where the old build made 20 networked link objects for the same wires (two per wire) plus a beam component each. Undo is one hidden token per click (never networked, never saved) instead of the networked link pair per wire, and destroying 2,000 wired gates no longer drags thousands of link objects along with them. A burst of wiring doesn't make all its pairs at once: the grouping lane makes a few a step (about 0.25 ms a step plus one pair, and one pair costs about a millisecond and a half — two new objects), so a 64-spoke hub wired in one tick completes its pairs over the next second or so.

## Known limits
Accepted trade-offs, with the reason:
- **One wire per input.** Wiring an input again replaces its wire, as in Wiremod; to combine several sources, put a gate in between.
- **Inspect shows numbers and port ids only.** The tool's status line isn't translated, so it carries no component names (the aimed component is what you're looking at).
- **Wire beams are plain lines** in the accent colour (a debug line), not wirebox's `wire.vpcf` rope: that effect uses the legacy particle system, which wirebox itself marks as broken. They may not show in every view mode.
- **The Circuit wire tool wires Circuit to Circuit only.** Scripts can't find stock components' signal ports (attribute reflection is blocked), so use Sandbox's own link tool between Circuit and stock entities; it works because Circuit's number and on/off ports are real signal ports.
- **Port values aren't saved.** After a duplicate, a save or a Blueprint paste, unwired inputs start at their defaults and wired inputs are pulled fresh from their sources.
- **Catalogue search matches English names.** Scripts can't translate text, so the search compares against English search words kept with each entry (its shown name and common synonyms, such as "join" or "concat" for Join text) and the last part of its phrase key, not the translated titles. A player searching in another language finds entries only by those English words.
- **Secondary (copy settings) isn't rate limited.** It changes only your own tool, on your machine; nothing reaches the server until you place.
- **Chip memory counts a string each time it is stored.** Scripts can't tell one string object from an equal copy, so an array holding the same long string many times counts it many times; counting equal text once would let a chip keep many real copies. A legal chip that keeps one long string in thousands of slots can therefore reach `MaxChipMemoryCells`; server owners can raise that budget in `CircuitChipPolicy`. Data built and thrown away within one tick isn't counted by the memory budget (the size-based op costs and the per-tick ops quota limit it instead).
- **A target finder's outputs can be up to a tenth of a second old** (it looks 10 times a second, so many finders don't each run a physics query every tick).
- **Components nobody owns share one sound rate.** Sound emitters whose owner has left (or that were never owned) count together as one player for `SoundsPerPlayerPerSecond`, so between them they start at most 20 sounds a second. Giving each one its own window would let orphaned emitters escape the per-owner limit.
- **The chip memory walk's time isn't asserted by tests.** The walk after each run is timed into the tick's CPU time, so the soft time quota covers it, but how long it takes depends on the host; the tests check only that its timer is stopped afterwards.
- **Readouts are cut and per watcher.** The inspect and wire tools show at most `MaxReadoutChars` (256) characters of a component's ports, ending in "…", and only for what you aim at or pinned; a chip's readout starts with its ops and CPU µs. Syncing every readout to everyone cost megabytes a second on a full server.
- **A screen shows its newest content at most 8 times a second.** Faster changes in between are skipped, not queued; a player whose screens send more than `DisplayCharsPerPlayerPerSecond` characters in a second sees updates wait for the next second. Same-colour pixel runs aren't merged into one draw (the look can't be checked by the automated tests).
- **Busy circuits run a tick late under load.** When an owner passes `MaxWorkPerOwnerPerTick` or `MaxWorkMsPerOwnerPerTick` (or the server `MaxWorkPerTick` or `MaxWorkMsPerTick`), the rest of their components evaluate next tick; when chips pass `OwnerTimePerTickMs` or `ServerTimePerTickMs`, their timers and intervals run on a later tick (late, not lost), and input changes and chat lines are handled on the chip's next turn. Within one owner the chips that waited longest go first, so with many busy chips each runs about every (chips / turns per tick) ticks. The time budgets are measured, so how much fits in a tick depends on the host's speed.
- **Components past a component cap stay inert.** One that arrives past `MaxComponentsPerPlayer` or `MaxComponentsTotal` (a Blueprint or Duplicator paste, a save, an owner given afterwards) keeps its place but doesn't evaluate, think, send or count; its readout says "Too many components". It comes alive within a few seconds once there is room. The place tools refuse instead.
- **A held chat line can't be hidden, and only the latest waits.** When a chip's owner has no chip time left, a chat line is held for the chip's next turn; by then the message was already shown, so `hideChat` doesn't apply, and a newer line replaces a held one.
- **Pasted chips may start a few seconds late.** A chip that arrives with a program compiles within its owner's `CompilesPerSecond` and chip time (copies of a program already compiled start at once); the rest wait a tick or more.
- **A full wireless channel leaves radios silent.** Past `MaxMembersPerChannel` a radio or numpad neither hears nor sends on that channel until a member leaves; it gives no error.
- **Lamps and indicators show their newest look at most 10 times a second on average.** A few quick changes show at once (up to 10 in a burst); faster changes after that are skipped, and the level and colour are rounded to 8-bit steps.
- **Sensors keep their last reading when the physics budget is spent.** A ranger, forcer or finder over its owner's or the server's queries this tick keeps its outputs; a chip's find returns an empty array and `findCanQuery()` reads 0. A ranger traces at most 20 times a second, a forcer with Force 0 doesn't trace (its Hit output reads off), a socket looks for plugs 4 times a second, and a finder looks no further than 2048 units.
- **Ownership changes are picked up by the sweep.** Per-owner counts (components, wires, chips) follow an owner given right after placing at once, but a later ownership transfer is noticed when the sweep reaches the component (at most a few seconds on a large server).
- **New Sandbox links on a Circuit output start repeating when the sweep finds them.** A changed value is sent down a new stock Sandbox link at once; repeating an unchanged value every tick (for thrusters) starts when the sweep reaches the component, at most a few seconds on a large server.
- **Wires pasted with Blueprint count toward `MaxWiresPerPlayer` but aren't refused.** The cap is checked when a player wires; a paste brings its wires as they were.
- **Chip sounds reach every client.** They share the owner's and server's sound windows, but aren't filtered by distance (scripts can't pick connections by position cheaply).
- **No per-player ops budget.** Chips are bounded per player and server by CPU time (`OwnerTimePerTickMs`, `ServerTimePerTickMs`), which covers what ops would; a separate `OpsPerPlayerPerTick` wasn't added.
- **A chip's holograms removed by something else count until the chip next runs.** A sleeping chip doesn't check its holograms every tick, so one deleted by cleanup keeps counting toward the caps until the chip wakes.
- **Wire beams and screens draw only within 3000 units of your view** (`CircuitView.DrawDistance`), and never on a dedicated server, so a full map doesn't draw thousands of lines and pixels every frame.
- **Big contraptions settle over several steps.** With the 64-player gate lane (2 ms a step) a change that reaches thousands of gates settles over many steps (2000 gates: 27–79 steps on the test machine) instead of within one; owners are served in turn, so each owner's gates move at the same pace. Hosts with fewer players can raise `MaxWorkMsPerTick`.
- **A gate step can spend the lane plus two items, not one.** The tidy-up sweeps check the lane once per batch of 16 components, so a batch that starts just inside the lane can finish past it (one item), and the step's first evaluation always runs, so time carried in from between steps can slow a step but never stall it (the second). The worst step is therefore `MaxWorkMsPerTick` plus the largest sweep batch plus the largest evaluation; the budget test asserts that bound (`limit + 2 × largest item`), which is wider than the shared acceptance rule of lane plus one item.
- **Chips get less per step by default.** `OpsPerTick` 1200, `TimePerRunMs` 5, `OwnerTimePerTickMs` 1 and `ServerTimePerTickMs` 2.5 (were 4000, 12, 8 and 12) keep a full server smooth; a chip that did more per tick halts with "Tick quota exceeded" or runs less often. Hosts can raise them in `CircuitChipPolicy`.
- **A chip's `removed` event may not run during a mass removal.** When many chips go in one step (a cleanup, an undo, a player leaving), the events share `RemovedEventMsPerTick` (2 ms); the rest of that step's chips are removed without their event. A chip removed on its own always runs it.
- **Wireless resets reach members at the next step.** When a member leaves, the slots it sent go back to their defaults for the remaining members at the next step, once per slot, not at once.
- **Many holograms are destroyed over a few steps.** A chip that clears more than `ImmediateRoots` (8) holograms at once (removed, halted, reset, or deleting in a loop) hands them to the removal queue and nothing is destroyed in that frame, however many chips cleared at once: the step's one removal-lane drain destroys them, at most `RemoveObjectsPerTick` (64) objects a step, so 64 holograms are gone about one step later and every chip that cleared in the same frame shares that cap. They stop counting and can't be found or targeted at once but stay visible until then. Destroy is deferred by the engine, so each step's destroy cost lands at the start of the next frame.
- **Not yet done (planned):** holograms in one networked set instead of a networked object each, budgets that adapt to the measured step time, frame-driven tests of the lanes (the tests drive steps directly), and runs with real joined clients (`-joinlocal`).

## Not automated
These need a person with mouse and keyboard in a real game:
- Wire tool in the world: the port markers on the aimed part (names, signal colours, the wired dots, spread over the part's top, legible from two to eight metres), the green glow on ports that would take the wire being made and the dim on the rest, the line from the started port to the crosshair, the hint line at each step ("Click an output or an input", "Click a compatible port", "Cancel wire", "Right-click to unwire"), the listing of where a port's wires go in the status line, and the crosshair turning red over a port that doesn't fit. The pick, the flow and the hints are tested on the host; what the markers look like is not.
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
- Confirm the Entities menu has no Circuit entries. Check that Gate and Component have separate lists under Tools and that placement and undo work after a script reload.
- The time lanes under real frames: the tests call the step directly and time it, so how a full server feels (frame pacing, catch-up steps, the deferred destroy cost landing next frame) needs a real 64-player session.
- Expression Chip editor: typing in the multi-line editor, inline syntax colours, clicking completions, the problems list and jumping to a line, the sample list, Save/Delete/New in the file library (the open file's accent border and check, the red notice for a bad name or a missing file, the buttons' look), and the tool's primary/secondary/reload input with real traces and its Upload program / Place chip hint (the host halves of upload, check, copy and reset are tested).
- Chips in play: the red error label over a halted chip; `print` reaching the owner's chat and `hint` notices; real chat messages reaching `event chat` and `hideChat` hiding them (the host path is tested with direct calls); holograms drawing on clients (the synced model and colour are tested on the host); sounds being heard; `applyForce` moving props physically over time (the capped force is tested); chip native signals in Sandbox's link tool.
- Copying or uploading to someone else's chip (`not_yours`): the host has access to everything in a single-player test.
- Owner RPCs refusing other clients: the chip tool's `Answer` and `Receive` are `[Rpc.Owner( NetFlags.HostOnly )]`, so another player can't swap your program or fake results; a single-player test has no second client to try.
- Chip editor confirmations: New, opening a file or sample, copying a chip over unsaved changes, and Delete need a second click within 3 seconds (the guard's logic is tested; the notice and clicks aren't).
- Unwiring from a client: reload reads the host's synced list of wired inputs (`WiredInputs`, tested on the host) instead of the unsynced wire list.
- A second player's chat reaching another player's chip (and not being hidden by it): a single-player test has one connection, so this is tested with a chip owned by nobody.
- Chips duplicated or saved through Sandbox's UI and pasted with Blueprint (cloning is tested).
- Readouts over the network: the inspect and wire tools ask the host to watch what they aim at, and the status line fills in on a client (the tests check the host side and the per-watcher filter, not a second machine).
- Screens and the camera on a client: text, console and digital screens update at most 8 times a second and stop drawing past 3000 units; the camera controller's view reaches only the seated player.
- Pressing a button from across the map does nothing; pressing it by hand works.
