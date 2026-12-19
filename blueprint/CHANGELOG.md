# Blueprint changelog

## Unreleased
- Hardening after review:
  - NaN and infinite numbers can't bypass the reach check: bounds or origins that aren't finite make a file unreadable (`bad_file`), objects whose transforms aren't finite refuse the paste (`bad_file`), a non-finite aim point or area centre is no target, and every distance check fails on NaN.
  - `BlueprintPolicy.MaxScale` (100): a paste with any object scaled past it is refused (`too_large`).
  - The paste driver cancels a paste between ticks once its player has left, without waiting for another action.
  - A loaded blueprint is held by the owner (ghost, Paste hint) only after the host accepts the upload; a refused upload keeps the previous one.
  - Architecture documents why uploads skip `FireToolAction`, why paste skips `CanTarget`, and what the area copy reach covers.
  - Tests: non-finite bounds, origins, object, child and aim positions; scale limit; driver cancel on departure; held-only-after-accept uploads.
- Host validation fixes:
  - The blocklist now also refuses action graph components and the legacy gradient and cubemap fog, as the Duplicator does; pasted objects are read with scripts disabled.
  - Reach is checked against every object a paste would make, not just the aim point, so a hand-made file can't place objects far away through object offsets, bounds or its original position. Original-position pastes need a player too.
  - Area copies must be centred within `MaxCopyDistance` of the player.
  - `MaxTotalObjects` limits every object in a blueprint, children included.
  - Pastes are tracked, so tool action listeners see the created objects in `PostActionData.CreatedObjects`.
  - Building block models are prewarmed before a paste brings objects in; a blueprint whose packages failed to install is refused (`packages`).
  - Players who left lose their held blueprint and running paste on the next copy, upload or paste.
  - Tests: Circuit-style component references in a wire list, Chip-style long source through a chunked upload, pasted owners, component id remapping, forged offsets/bounds/origins, area reach, total object limit, spawn-event, empty and package refusals, the tool's tracked post-action and departed players.
- Phase 3: Blueprint on top of Sandbox's Duplicator.
  - Copy by connected selection (welds, ropes, no-collides, links and wires) or area box selection, optionally with connected objects.
  - Blueprint files are Duplicator dupes plus their copy origin; a file library with folders in `data/blueprint/` (save, load, rename, delete, folders), plus export to the clipboard and import from pasted text, in a browser sheet.
  - Chunked client-to-host upload and host-to-client download with `BlueprintPolicy` size, chunk and object limits.
  - Queued paste (N roots per tick, progress in the status line, a notice when done), frozen, at the original position, keep or strip constraints, tinted ghost preview, one undo entry per paste.
  - The host re-checks every paste against the Duplicator's blocked components, gives pasted objects fresh ids and clears references outside the paste, and raises Sandbox's spawn events so its limits apply.
  - `BlueprintPolicy`: object, size, chunk, per-tick, area, distance, cooldown and original-position limits plus an `Allow` rule.
  - Play-mode tests for the round trip (transforms, ManualLink pair, weld, [Property] values and references), selection, transfer, paste options, queue, refusals, upload, sanitizing, blocklist, policy and library.
- Project scaffold: tool, host contract, shared look, phrases.
