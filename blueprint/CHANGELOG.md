# Blueprint changelog

## Unreleased
- Phase 3: Blueprint on top of Sandbox's Duplicator.
  - Copy by connected selection (welds, ropes, no-collides, links and wires) or area box selection, optionally with connected objects.
  - Blueprint files are Duplicator dupes plus their copy origin; a file library with folders in `data/blueprint/` (save, load, rename, delete, folders) and import/export with Sandbox's Duplicator saves, in a browser sheet.
  - Chunked client-to-host upload and host-to-client download with `BlueprintPolicy` size, chunk and object limits.
  - Queued paste (N roots per tick, progress in the status line, a notice when done), frozen, at the original position, keep or strip constraints, tinted ghost preview, one undo entry per paste.
  - The host re-checks every paste against the Duplicator's blocked components, gives pasted objects fresh ids and clears references outside the paste, and raises Sandbox's spawn events so its limits apply.
  - `BlueprintPolicy`: object, size, chunk, per-tick, area, distance, cooldown and original-position limits plus an `Allow` rule.
  - Play-mode tests for the round trip (transforms, ManualLink pair, weld, [Property] values and references), selection, transfer, paste options, queue, refusals, library and exchange.
- Project scaffold: tool, host contract, shared look, phrases.
