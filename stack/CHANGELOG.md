# Stack changelog

## Unreleased
- Wave 4:
  - README: in Limits, "went away" means the toolgun or the pawn; a disconnect isn't counted (Sandbox forgets departed players). Known limits now list that, that the tests can't watch Sandbox count copies, and the two test hooks on the host state.
- Wave 3:
  - The tool's status shows a running stack's progress as numbers ("12/40", new synced `PendingTotal`), like Blueprint's paste.
  - The crosshair turns red over a prop that isn't yours (the host already refused it).
  - Wording matches the other Buildkit tools: "Stacking", "Wait for your stack to finish", and the direction "Forward" (was "Front"; the enum value `StackDirection.Front` is unchanged).
  - Copies of a stack whose tool or player went away mid-stack are now counted toward the owner's Sandbox limits by the host (`StackSandboxLimits.Count`), so they no longer escape Sandbox's prop and constraint limits.
  - Stopping a stack never throws, even when its end callbacks fail, so one broken stack can't stop the queue, pruning or `Clear` from handling the others.
  - Tested: the host's check refuses a stack past Sandbox's limits (through a test override of who Sandbox limits), and the host counts orphaned copies but not finished ones a second time.
  - README: `## Rules` is now `## Limits`, with a new `## Known limits` section for the accepted trade-offs.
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
