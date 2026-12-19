# Align changelog

## Unreleased
### Wave 3
- `AlignPolicy.Reset()` puts every limit back to its default (as `StackPolicy` and `BlueprintPolicy` have).
- Players who left are looked for at most every 5 seconds (`AlignRateLimit.PruneInterval`), not on every request, and their undo markers are removed on any request, not only actions.
- A player list that is empty (a game hiding `Connection.All`) or missing the caller forgets nobody, so it can't remove every undo marker and break undo of earlier actions.

### Finishing pass
- Removing and clearing constructs and averaging points go through the host game's tool-action events (reload and secondary), so a host game can cancel them, and removing and clearing count against the request rate limit (new hook `AlignHostHooks.Edit`).
- Players who leave are forgotten: their request times on every request, their undo markers on the next action.
- The pick switches name every multi-click mode explicitly; an unknown one is refused instead of falling into the plane branch.
- A tool with no player refuses with "You need to be playing to do that" instead of "Align isn't running on this server".
- The crosshair is red over objects you can't move, not only over the map.
- Settings are ordered by group (`Order`), and worded like the rest of Buildkit: *Relative to* (was *Axes*), *Move step* (was *Step*), *Turn step* (was *Angle step* in the Nudge group).
- The construct sheet uses Sandbox's themed `UIButton`s, with an icon-only remove button ("Remove" tooltip), and its heading uses the settings group header style.
- README follows the Buildkit layout: an input table, Settings, Limits, Known limits and Not automated.

### Review fixes
- The host refuses pick modes, actions, axes and nudge directions that name no value ("That setting isn't valid"), instead of letting a modified client reach a default branch (an unknown pick mode could index past its clicks).
- Per-player rate limit: `AlignPolicy.MaxRequestsPerSecond` (10, 0 = off) over picks, averages and actions, refused with "Slow down a little".
- The host re-checks access to the object that actually moves (the clicked object's networked root), not only the clicked one.
- A construct whose position or direction isn't a real number (from a model's bones or attachments, or an average) is refused.
- A tool with no player refuses actions instead of moving without an undo entry.
- The settings sheet uses only Sandbox theme variables and mixins (no pixel sizes apart from hairline borders).
- The world drawing is worked out as segments first, so tests check what is drawn and in which colour.

### First version
- Constructs: points (hit, bounding-box centre, nearest bone, nearest attachment, midpoint, average), lines (two points, hit normal) and planes (hit normal, three points). Stored per player on the host, anchored to the object they were picked on, copied to the owner.
- Actions: move point to point, align line to line (optionally onto it, optionally reversed), rotate around a line, mirror across a plane, snap to grid (position and angles), local/world offsets, nudge move and nudge rotate. Every client value is clamped by `AlignPolicy`.
- One undo entry per action, through hidden undo markers that put the object back.
- Construct list sheet (with the tool's settings), world drawing of constructs, multi-click progress in the pick hint.
- Pure `AlignMath` with play-mode tests for every action, pick, refusal, codec and undo.
- Project scaffold: tool, host contract, shared look, phrases.
