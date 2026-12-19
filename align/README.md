# Align

Move, rotate and mirror props precisely using points, lines and planes.

Part of [Buildkit](../README.md). Behaviour follows ACF-Team/precision-alignment (MIT, credited in `THIRD_PARTY_NOTICES.md`).

## Use
Pick **Align** from the toolgun's tool list.

1. **Pick constructs** with secondary fire. *Secondary picks* in the settings chooses what a click makes:
   - **Points**: hit position, bounding-box centre, nearest bone, nearest attachment, or a midpoint (two clicks).
   - **Lines**: through two points (two clicks, pointing from the first to the second), or along the hit surface's normal.
   - **Planes**: at the hit surface, or through three points (three clicks).
   You can pick on anyone's prop or on the map. Constructs picked on a prop move with it. During a multi-click pick the secondary-fire hint asks for the next point ("Pick 2nd point").
2. **Choose an action** in *Primary does*, then primary fire on the prop to move:
   - **Move point to point**: moves the prop so the *from* point lands on the *to* point.
   - **Align line to line**: turns the prop so the *from* line points along the *to* line, and (with *Move onto the line*) slides it onto that line. *Reverse direction* points it the other way.
   - **Rotate around line**: turns the prop around the *from* line by *Rotate angle*.
   - **Mirror across plane**: reflects the prop's position and facing across the *from* plane.
   - **Snap to grid**: puts the prop's origin on the grid, and its angles on *Angle step* (0 keeps them).
   - **Offset**: moves by *Move by* and turns by *Turn by*, along the prop's axes or the world's (*Axes*).
   - **Nudge move / Nudge rotate**: one small step along, or around, *Direction*.
3. **From / To slots**: 0 means automatic (the first construct of the right kind, then the next one). In the settings sheet's construct list, press **From** or **To** on a row to use that one. The constructs in use are drawn in the accent colour in the world and outlined in the list.
4. **Reload** clears every construct. The list also has **Average points** (adds a point at the average of all points), **Clear**, and a remove button per row.

Every action is one undo entry: undo puts the prop back exactly where it was.

## Limits (host)
`AlignPolicy` sets the most constructs per player (32), how far a pick may be (4608 units), the largest move per action, offset and grid sizes, and how many picks and actions a player may send per second (10; more shows "Slow down a little"). Ownership comes from the host game: you can only move props you're allowed to.

## Not automated
These need a real mouse and keyboard; check them by hand in the Sandbox gamemode:
- Secondary fire picks on the object under the crosshair and the world drawing (crosses, arrows, plane squares) appears on screen, with the source/target in the accent colour. (Which lines are drawn, and their colours, is tested; that the overlay shows them is not.)
- During a multi-click pick (midpoint, line through 2 points, plane through 3 points) the secondary-fire hint changes after each click: "Pick 2nd point", then "Pick 3rd point" for planes, then back to "Pick point" / "Pick line" / "Pick plane" once the construct is made. Switching *Secondary picks* mid-way starts over.
- The settings sheet: construct list rows, From/To/remove buttons, Average and Clear, and the property rows below it render with Sandbox's theme (the heading in its uppercase section style, rows as tall as a control, light and dark themes both readable), and selecting a row doesn't resize it.
- Primary fire runs the chosen action, the toolgun effect plays, and the crosshair turns red over the map.
- The Undo key (and the undo history menu) puts the prop back, with the "Align …" title.
- Refusal toasts: aiming at another player's prop in a multiplayer game shows "That isn't yours" (needs a second client; the host also re-checks the networked object that actually moves, which a host-run test can't refuse because the host may move anything).
- The rate limit as a player feels it: clicking normally is never refused, while holding a macro on the toolgun shows "Slow down a little".
- A second client sees the prop move; the owner's construct copy arrives over the network (`ReceiveConstructs`).
