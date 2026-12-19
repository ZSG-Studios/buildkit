# Stack changelog

## Unreleased
- Stack tool: count, direction (up/down/front/back/left/right) relative to the prop or the world, offset, rotation, rotate per item.
- Options: freeze, weld chain or to the original, no-collide neighbours, copy material, colour and physics material.
- Live ghost preview tinted with the shared ghost look; copies past the host limit show invalid.
- Host: clamped requests, `StackPolicy` (per stack, total, rate, spawns per tick), one stack at a time per player, queued spawning, one undo group, owner set on copies and constraints.
- Pure placement math in `StackPlacement` with exact play-mode tests; 17 test classes cover placement, clamping, rate, source finding, refusals, jobs, welds, no-collide, copy options, freeze and the queue.
- Project scaffold: tool, host contract, shared look, phrases.
