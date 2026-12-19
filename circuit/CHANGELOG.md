# Circuit changelog

## Unreleased
- Values: Number, Bool, String, Vector, Angle, Entity, Array, Table, with cleaning, conversion and deep comparison.
- Ports and `CircuitComponent`: declared ports, typed readers, change-detecting outputs, Number/Bool ports mirrored as stock Sandbox signal ports.
- Host system: immediate delivery with change detection, per-component and per-tick loop guard, thinking components, native re-send, readouts, pruning of dead wires.
- Wires saved as properties with a ManualLink pair and a beam; refusals for missing ports, kind mismatch and the per-component limit.
- Tools: Wire (replaces the placeholder, still `circuit_wire`), Inspect, Gate and Spawn with a searchable catalogue sheet.
- First gate set: 65 arithmetic, comparison, logic, memory, time, selection, trigonometry, vector/angle and string gates.
- Play-mode tests for all of the above, including the bridge to stock Sandbox signals in both directions.
- Project scaffold: tool, host contract, shared look, phrases.
