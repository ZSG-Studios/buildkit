# Align changelog

## Unreleased
- Constructs: points (hit, bounding-box centre, nearest bone, nearest attachment, midpoint, average), lines (two points, hit normal) and planes (hit normal, three points). Stored per player on the host, anchored to the object they were picked on, copied to the owner.
- Actions: move point to point, align line to line (optionally onto it, optionally reversed), rotate around a line, mirror across a plane, snap to grid (position and angles), local/world offsets, nudge move and nudge rotate. Every client value is clamped by `AlignPolicy`.
- One undo entry per action, through hidden undo markers that put the object back.
- Construct list sheet (with the tool's settings), world drawing of constructs, multi-click progress in the pick hint.
- Pure `AlignMath` with play-mode tests for every action, pick, refusal, codec and undo.
- Project scaffold: tool, host contract, shared look, phrases.
