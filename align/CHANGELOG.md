# Align changelog

## Unreleased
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
