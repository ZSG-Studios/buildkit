# Stack

Place copies of a prop in a row, in any direction, with offsets, rotation and welds.

Part of [Buildkit](../README.md). Status: Phase 1 complete (automated tests pass; see "Not automated" for what still needs a hand check in game).

## Use
Pick **Stack** from the toolgun's tool list and aim at a prop. A ghost shows where every copy will go: white when it will work, red for copies past the server's limit.

| Input | Does |
|---|---|
| Primary | Stack the prop under the crosshair |
| Secondary | Next direction (up, down, front, back, left, right) |
| Reload | Reset offset and rotation to zero |

The secondary hint names the current direction ("Change direction (now up)"), and the primary hint says "Stacking, wait for it to finish" while a big stack is still being placed.

## Settings
**Layout**
- **Count**: how many copies (1 to 100).
- **Direction**: up, down, front, back, left or right.
- **Relative to**: *Prop* uses the prop's own axes, so a tilted prop stacks along its tilt; *World* always uses the world's axes.
- **Offset**: extra distance between copies (x forward, y left, z up), in the same axes.
- **Rotation**: pitch, yaw and roll for each copy, about its centre.
- **Rotate each copy further**: copy 1 is turned once, copy 2 twice, and so on. In prop space the stack follows the turn, so a yaw while stacking forward makes an arc or a ring.

**Options**
- **Freeze**: copies don't move.
- **Weld**: *Chain* welds each copy to the one before it (the first to the original); *To original* welds every copy to the original.
- **No-collide neighbours**: each copy ignores the one before it (and the first ignores the original).
- **Copy material / colour / physics material**: take the original's material override, tint and physics surface.

## Rules
The server decides. By default a stack may have 50 copies, you may have 500 stacked props, start 30 stacks a minute and run one stack at a time. Big stacks are placed a few copies per tick; you get a short notice when they finish. The whole stack is one undo entry. You own every copy, and ownership rules (prop protection) apply to the prop you stack.

Sandbox's own server limits count too. Sandbox checks a tool action before it runs, but not for every object a stack makes, so Stack checks the whole stack itself: every copy against the prop limit (and the explosive or ragdoll limit when the prop is one), and every weld and no-collide against the constraint limit. If the stack doesn't fit, nothing is placed and you're told how much room is left ("Server limit for props is 200: room for 3 more"). As in Sandbox, these limits only apply in multiplayer, and never to the host. Your copies count toward them once the stack is finished. Known gap: if your toolgun or player goes away while a stack is still being placed, the stack stops and the copies already placed stay, but Sandbox doesn't count them (Stack's own 500-prop total still does).

## Not automated
These need a real player with mouse and keyboard. Check them by hand in the editor's play mode:
- The ghost follows the crosshair, shows one copy per count (up to 50), and turns red past the server limit (set `StackServerHost.Policy().MaxPerStack` low to see it). The crosshair dot turns red when the count is over the limit.
- Primary stacks, the toolgun shoots its effect, and the refusal line shows when over a limit ("Stack limit is 50").
- Secondary cycles the direction and its hint names the new one; reload zeroes offset and rotation; the primary hint reads "Stacking, wait for it to finish" during a long stack.
- One undo (Z) removes the whole stack, including welds, even for a stack placed over several ticks.
- Stack 20 props up with rotation, weld and freeze: they stand still and hold together after unfreezing one with the physgun.
- Settings save between sessions (tool cookies) and show in Sandbox's tool menu with the Layout and Options groups and the enum titles.
- Second client: the copies, welds and colours replicate, and the client's own ghost shows the host's limit.
- Second client, Sandbox limits: with `sandbox.limit.props` set a few above the client's prop count, a stack bigger than the room left is refused with the server-limit line, a smaller one is placed, and afterwards Sandbox's own limit counts the copies (spawning one more prop past the limit is refused by Sandbox). The same with welds and `sandbox.limit.constraints`. (The host is never limited, so the tests check the arithmetic against the local player's counts and the host's exemption, not a refused client.)
- Second client, prop protection: stacking another player's prop is refused with "That isn't yours" (locally the host may use everything, so this can't be triggered by the tests).
- Second client leaving mid-stack: the stack stops, what was placed stays, and the host forgets the player (the tests prune a made-up departed player).
