# Blueprint changelog

## 26 December 2026

- Builds that are welded or wired in loops copy and paste at any length. Only one part with more than 2,000 connected objects is refused.
- Limit notices give the number and what to do, and a copy says when something was left out.
- A wired turret and a wired Sign copy and paste with their Circuit part.
- If a part had a wire or link to something outside the copy, a notice says it was left out.

## 24 December 2026

- Runs in normal Sandbox again and needs nothing else. The Sandbox Extender is dropped.
- Removed: changing Blueprint's limits from the console. The built-in limits are unchanged.
- A blueprint holding Circuit's removed Microphone, Voice Command gate or Voice Speaker still pastes. The part keeps its wires, is named Removed and does nothing.
- A copy leaves out objects a protection addon keeps from your toolgun, with their joints and wires, and says so.
- Blueprints saved in the Sandbox Extender don't show up in Sandbox; the [readme](README.md) says how to copy them over.
- Fixed an error when copying a single target.
- Game makers: check permissions with a rule object, `BlueprintBuildGuard.Use( rule )`. `Install( func )` still works.
- Known limit, also in the earlier Workshop build: blueprints with Circuit parts saved before 21 December 2026 can't be pasted (the save has no format marker). Copy the build again.

### Also in this build, not yet seen working in game

- A notice that is still on screen is not shown again below itself.
- Circuit's Wheel and Remote Notifier are on the list of parts a copy can carry.
- Changes so that copy, paste, the browser and server limits keep working after a script reload, and so that Blueprint pauses and says why if its permission check is lost.

## Earlier Workshop build

- Copy and paste run over several steps, with the progress in the tool's status. Players take turns, so a busy server stays responsive.
- Blueprint recognizes Circuit’s Player Filter gate and reconnects its inputs and outputs on paste.
- Games can [exclude Blueprint or individual Circuit parts](Docs/Architecture.md#game-item-exclusions). The host checks nested parts and rechecks queued work when rules change. Existing files stay intact.
- Combined Circuit inputs keep their sources and modes through a paste. Blueprint rejects duplicate connections, conflicting modes and malformed wire endpoints before reading objects into the scene.
- Circuit wire labels stay exactly as entered, even when a label looks like an object ID.
- Hosts can [queue bulk cleanup](Docs/Architecture.md#bulk-cleanup) across fixed steps. Player undo still disables the whole paste immediately.

- Queued pastes share time across builders. The host can defer work on busy steps. A paste has 120 seconds from the initial request, including queue time. Cleanup can continue afterward.
- [Host permission API](Docs/Architecture.md#host-permission-hook) documents the optional Safeguard integration.
