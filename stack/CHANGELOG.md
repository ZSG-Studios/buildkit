# Stack changelog

## 24 December 2026

- Runs in normal Sandbox again and needs nothing else. Removed: the Stack limits a server owner could set from the console. The built-in limits stay.
- Stack keeps working after scripts reload in a running game.
- With **Copy material** on, copies keep the original's Surface look.
- Game makers: check permissions with a rule object, `StackBuildGuard.Use( rule )`. `Install( func )` still works.

## Earlier Workshop build

- Big stacks are placed and undone over a few steps, with the progress in the tool's status, so a busy server stays responsive.
- Games can [exclude Stack, welding or adjacent collision filters](Docs/Architecture.md#game-exclusions). The host checks each copy. Completed copies remain undoable if a restriction stops placement.
- The sheet avoids unsupported property-name lookups and keeps saved options accessible so players can turn them off.
- Hosts can [queue bulk cleanup](Docs/Architecture.md#bulk-cleanup) for independent objects that may remain active until their turn. Player undo still disables queued copies immediately.

- Use **Add rotation per copy** to build curves. Copying and attaching a weld can require different permissions. The host checks access again while a job runs.
- [Host permission API](Docs/Architecture.md#host-permission-hook) documents the optional Safeguard integration.
