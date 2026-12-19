# Buildkit style

All four addons should feel like one tool. When in doubt, do what Sandbox's own tools do.

## Settings
- Plain settings are `[Property]` on the tool, with `Title( "#<addon>.setting.x" )`. The host game draws them: Sandbox's tool menu and presets today, DarkRP Next's tool sheet later. Don't build a panel for something a property can express.
- A custom sheet (`ICustomSettingsSheet`) is only for what properties can't show: the wire port picker, the Chip editor, the Blueprint browser and the Align construct list. Sheets load `<addon>/Client/<Name>.scss` and use Sandbox's theme variables, never hard-coded colours or pixel sizes.

## In the world
- **Crosshair:** Sandbox's own dot, which turns red when the action would be refused. Set `IsValidState` in `OnControl` (scripts can't draw their own HUD).
- **Ghosts:** placement previews are tinted `<Prefix>Look.Ghost( valid )`, translucent white or translucent red.
- **Selection:** selected objects, picked points and active wires use `<Prefix>Look.Accent`.
- **Hints:** every action registered with `RegisterAction` has a short verb phrase ("Place", "Copy", "Pick point"). Use `Status` for live readouts (count, distance, progress), never extra HUD text.
- **Refusals:** one short line through `<Prefix>Refuse.Send`. Say what's wrong, not what the code checked ("That isn't yours", "Stack limit is 50").
- **Success:** usually silent. The world change, the toolgun sound and the undo entry are enough. A notice is only for things that finish later (a queued paste, an upload).

## Behaviour
- Primary fire does the main thing, secondary does the alternative or picks, reload clears or resets. Keep that order across all four tools.
- Selecting something never changes its size or layout in a list. Show it with the accent border and a small check.
- No hard-coded keys: use the toolgun's input actions so players can rebind them.
- Every change the world sees is one undo entry (one group for multi-object actions).
