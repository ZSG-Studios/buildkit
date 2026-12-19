# Stack changelog

## Unreleased
- Review fixes:
  - The end of a stack no longer touches a tool or player that went away while it was placed (it used to call `Track` and `FirePostToolAction` on a removed tool).
  - The host action path is split into `StackTool.Act` and tested end to end: tool action and listener cancel, missing host hook, clamped RPC values, one undo entry, caller-owned copies and constraints, post tool action with the copies.
  - Sandbox's own prop, explosive, ragdoll and constraint limits are checked for the whole stack before it is queued (`StackSandboxLimits`, refusal `stack.refuse.server_limit`); before, a player near Sandbox's prop limit could pass it by a whole stack.
  - Players who leave are forgotten and their running stack stopped.
  - A stack that throws is stopped without stalling the queue; a stack stops when its original stops being a usable prop or its owner loses access.
  - The tool status is gone: it translated phrases at run time, which scripts can't do, so reading it threw every frame. The hints now show the direction and a running stack.
  - 22 test classes.
- Stack tool: count, direction (up/down/front/back/left/right) relative to the prop or the world, offset, rotation, rotate per item.
- Options: freeze, weld chain or to the original, no-collide neighbours, copy material, colour and physics material.
- Live ghost preview tinted with the shared ghost look; copies past the host limit show invalid.
- Host: clamped requests, `StackPolicy` (per stack, total, rate, spawns per tick), one stack at a time per player, queued spawning, one undo group, owner set on copies and constraints.
- Pure placement math in `StackPlacement` with exact play-mode tests; 17 test classes cover placement, clamping, rate, source finding, refusals, jobs, welds, no-collide, copy options, freeze and the queue.
- Project scaffold: tool, host contract, shared look, phrases.
