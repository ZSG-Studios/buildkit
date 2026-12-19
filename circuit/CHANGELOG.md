# Circuit changelog

## Unreleased
- Fixed: the Component tool could be missing from the toolgun, because the Gate tool derived from it. Both now share a hidden base, `CircuitPlaceTool`.
- Unified UI: tool names are singular (Gate, Component); the Component tool's icon is `widgets` and the Chip tool's `memory`; the Gate/Component tools no longer show untranslated phrase keys in the status line, and Inspect's status shows only the live values; Inspect's Unpin and Wire's Next port hints show only when they'd do something; Wire's crosshair turns red over another player's component; the Chip hint says Upload program over a chip and Place chip elsewhere; wording matches the family ("Copy settings", "Slow down a little", "You've reached your chip limit", "There's no file with that name", "The program didn't arrive whole", a short Chip description).
- Chip editor: Sandbox buttons (`UIButton`) and icons, theme spacing and section headers, file refusals as a red notice (`CircuitNotice`), saving and deleting silent, the open file marked with the accent border and a check, numbers coloured blue instead of the refusal red. The catalogue sheet uses the theme's section headers, text entry and control height, nested under its root.
- Forcers and data sockets, like weld latches, only act on what their owner may touch (`CircuitPhysics.MayTouch`): never another player's props or another player.
- Sound emitters are also limited per owner (`SoundsPerPlayerPerSecond`, 20); target finders look `FinderScansPerSecond` (10) times a second and reuse their set; unwiring counts against the wire rate; a chip copy counts against `ChunksPerSecond`.
- Rate windows forget players whose actions have all expired; `CircuitLimits.Reset()` also clears the chip compile window (now `CircuitLimits.Compiles()`) and the sound window.
- Values: NaN and infinite vector and angle axes become 0, like numbers.
- Chip: `explode` charges before building and builds no part past `MaxCollectionItems`; the memory walk is timed into the tick's CPU time.
- README: input tables per tool, a Known limits section.
- Chip memory: copying and building data (array/table clone, reverse, add, keys, writes past an array's end, string `+`, concat and string functions) costs ops by size, too-long strings are refused before they are built, and a per-chip memory budget (`MaxChipMemoryCells`) halts a chip that keeps too much data; new hologram models are also capped per player per tick (`HologramModelLoadsPerPlayerPerTick`).
- Chip hardening: the wall-clock quota is now per run (`TimePerRunMs`, 50 ms) instead of 5 ms per tick, and the soft CPU average is 8 ms, so a loaded host or several chat messages in one tick no longer halt normal chips; compiles (Check, Upload, Reset) and upload chunks are rate limited per player; hologram model paths are cleaned and new models load at most `HologramModelLoadsPerTick` a tick; `hideChat` only hides the chip owner's own lines (policy `HideOthersChat`); chips ignore chat from players without a pawn; reprogramming a chip doesn't start it while its owner is over `MaxChipsPerPlayer`.
- Expression Chip (Phase 4): an Expression 2-style language (directives, typed variables, operators, if/while/for/foreach/switch, functions and methods, events, `#include`) compiled on the host to closures and run with per-tick ops and CPU-time quotas (hard and soft); libraries for numbers, strings, vectors, angles, arrays, tables, timers, entities (capped forces), chat, holograms (per-chip, per-player and per-tick caps), find and sound; `@inputs`/`@outputs` as real ports that keep matching wires on re-upload; `CircuitChipComponent` saving its program; the `circuit_chip` tool with an editor sheet (file library, problems list, coloured view, samples); `CircuitChipPolicy` limits; language guide and function reference in `Docs/Chip.md`; host tests for every library function, statement, quota, cap and tool action.
- Component catalogue: Button, Constant, Numpad input/output, Pod and Camera controllers; Lamp, Indicator, Text/Console/Digital screens, Sound emitter; GPS, Gyroscope, Speedometer, Ranger, Target finder; Forcer, Vector thruster, Hoverball, Hydraulic controller, Weight, Weld latch; Wireless radio, Data plug and socket. Each in the Spawn tool and Sandbox's spawn menu (`.sent`/`.prefab`), with host tests.
- Host channel bus for wireless components (radios, numpads).
- Policy: per-player component cap, spawn and wire rates (`component_limit`, `too_fast` refusals), and component limits (acceleration, range, mass, hover speed, camera distance, sounds per second).
- Wire links are owned before they're network-spawned, like Sandbox's link tool.
- Spawn and Gate tools draw a tinted placement ghost.
- Tests for the tools' host halves: cancel, settings, owner, undo, refusals.
- Values: Number, Bool, String, Vector, Angle, Entity, Array, Table, with cleaning, conversion and deep comparison.
- Ports and `CircuitComponent`: declared ports, typed readers, change-detecting outputs, Number/Bool ports mirrored as stock Sandbox signal ports.
- Host system: immediate delivery with change detection, per-component and per-tick loop guard, thinking components, native re-send, readouts, pruning of dead wires.
- Wires saved as properties with a ManualLink pair and a beam; refusals for missing ports, kind mismatch and the per-component limit.
- Tools: Wire (replaces the placeholder, still `circuit_wire`), Inspect, Gate and Spawn with a searchable catalogue sheet.
- First gate set: 65 arithmetic, comparison, logic, memory, time, selection, trigonometry, vector/angle and string gates.
- Play-mode tests for all of the above, including the bridge to stock Sandbox signals in both directions.
- Project scaffold: tool, host contract, shared look, phrases.
