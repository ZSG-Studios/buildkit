# Circuit changelog

## Unreleased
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
