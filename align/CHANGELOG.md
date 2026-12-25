# Align changelog

## 24 December 2026

- Runs in normal Sandbox again and needs nothing else.
- Align keeps working after scripts reload in a running game.
- Game makers: check permissions with a rule object, `AlignBuildGuard.Use( rule )`. `Install( func )` still works.

## Earlier Workshop build

- The host limits how many requests it takes, so a busy server may ask you to try again. Undo puts moved props back.
- Games can disable Align or individual actions. The settings sheet offers the remaining actions and keeps the saved selection. If that selection is blocked, choose another action under **Primary does**.
- The host rechecks the selected action after permission callbacks. If the action changes or becomes unavailable, the prop stays put and no undo entry is added.

- Select **Secondary picks** to mark reference geometry, then choose **Primary does** to move a prop. The host checks the clicked part and the movable root before applying a change.
- [Host permission API](Docs/Architecture.md#host-permission-hook) documents the optional Safeguard integration.
