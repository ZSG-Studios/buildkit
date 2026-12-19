# Align

Move, rotate and mirror props precisely using points, lines and planes.

Part of [Buildkit](../README.md). Behaviour follows ACF-Team/precision-alignment (MIT, credited in `THIRD_PARTY_NOTICES.md`).

## Use
Pick **Align** from the toolgun's tool list. You build *constructs* (points, lines and planes) with secondary fire, then primary fire moves a prop using them. The crosshair dot turns red over the map and over props that aren't yours.

| Input | Does |
|---|---|
| Primary | Run the action chosen in *Primary does* on the prop under the crosshair |
| Secondary | Pick a construct of the kind chosen in *Secondary picks* |
| Reload | Clear every construct |

**Picking.** You can pick on anyone's prop or on the map. Constructs picked on a prop move with it. Some picks take several clicks (a midpoint, a line through 2 points, a plane through 3 points); the secondary hint then asks for the next one ("Pick 2nd point", "Pick 3rd point"), and switching *Secondary picks* mid-way starts over.

**Actions.**
- **Move point to point**: moves the prop so the *from* point lands on the *to* point.
- **Align line to line**: turns the prop so the *from* line points along the *to* line, and (with *Move onto the line*) slides it onto that line. *Reverse direction* points it the other way.
- **Rotate around line**: turns the prop around the *from* line by *Rotate angle*.
- **Mirror across plane**: reflects the prop's position and facing across the *from* plane.
- **Snap to grid**: puts the prop's origin on the grid, and its angles on *Angle step* (0 keeps them).
- **Offset**: moves by *Move by* and turns by *Turn by*, along the prop's axes or the world's (*Relative to*).
- **Nudge move / Nudge rotate**: one *Move step* along, or one *Turn step* around, *Direction*.

**Construct list.** The settings sheet lists your constructs above the settings. **From** or **To** on a row makes the action use that one; the constructs in use are outlined in the list and drawn in the accent colour in the world. The header has **Average points** (adds a point at the average of all points) and **Clear**, and each row has a remove button.

Every action is one undo entry: undo puts the prop back exactly where it was.

## Settings
**Pick**
- **Secondary picks**: hit position, bounding-box centre, nearest bone, nearest attachment, midpoint (2 clicks); line through 2 points (pointing from the first to the second), line along the hit normal; plane at the hit normal, plane through 3 points.

**Action**
- **Primary does**: the action above.
- **From slot / To slot**: 0 means automatic (the first construct of the right kind, then the next one); a number picks that row of the list.

**Lines**
- **Move onto the line**, **Reverse direction**: for *Align line to line*.
- **Rotate angle**: degrees per click for *Rotate around line* (-360 to 360).

**Grid**
- **Grid size**: units (0.125 to 1024).
- **Angle step**: degrees the angles snap to (0 keeps them).

**Offset**
- **Move by**, **Turn by**: the offset per click.
- **Relative to**: *Prop* uses the prop's own axes, *World* the world's. Also used by the nudges.

**Nudge**
- **Direction**: forward, back, left, right, up or down.
- **Move step**: units per *Nudge move*.
- **Turn step**: degrees per *Nudge rotate*.

## Limits
The server decides. `AlignPolicy` sets the most constructs per player (32), how far a pick may be (4608 units), the largest move per action, offset and grid sizes, and how many picks, actions and list changes a player may send per second (10; more shows "Slow down a little"). Ownership comes from the host game: you can only move props you're allowed to.

## Known limits
Accepted trade-offs, with why:
- **Mirroring keeps props the right way out.** Mirror reflects the prop's origin and its forward and up axes, and works out left from those, so the result is a proper rotation and the model isn't turned inside out. It doesn't copy precision-alignment's per-model exception table, so an asymmetric prop may need a manual 180 degree turn after mirroring.
- **A prop someone is holding may jump back.** The host moves the prop by setting its transform. If a client owns the prop's network state at that moment (for example while holding it with the physgun), that client can overwrite the move.
- **Bones only on animated models.** The nearest-bone pick reads bones from `SkinnedModelRenderer`. A prop drawn with a plain `ModelRenderer` gets "That model has no bones".
- **Undo uses hidden markers.** Sandbox's undo removes objects, so each action makes one hidden, unsaved, unnetworked marker object that puts the prop back when its undo entry runs. A player keeps at most `MaxUndoMarkers` (128, Sandbox's undo history length); when a player leaves, their markers are removed by the first Align request after the next 5-second check.
- **Players who left are only forgotten when the player list can be read.** The host looks for players who left (their request times and undo markers) at most every 5 seconds, not on every request, to avoid work per click. It reads `Connection.All`; when a game hides that list (it comes back empty) or the list doesn't hold the player asking, nothing is forgotten, because forgetting everyone would break the undo of every earlier Align action. Leftovers are bounded: each player keeps at most `MaxUndoMarkers` markers and a few request times.
- **List changes share the request budget.** Removing or clearing constructs counts against the same per-second limit as picks and actions, so holding reload on a macro is refused like any other spam.
- **Ownership refusal can't be tested on one machine.** The host may move anything, so "That isn't yours" is only seen with a second client (see below).

## Not automated
These need a real mouse and keyboard; check them by hand in the Sandbox gamemode:
- Secondary fire picks on the object under the crosshair and the world drawing (crosses, arrows, plane squares) appears on screen, with the source/target in the accent colour. (Which lines are drawn, and their colours, is tested; that the overlay shows them is not.)
- During a multi-click pick (midpoint, line through 2 points, plane through 3 points) the secondary-fire hint changes after each click: "Pick 2nd point", then "Pick 3rd point" for planes, then back to "Pick point" / "Pick line" / "Pick plane" once the construct is made. Switching *Secondary picks* mid-way starts over.
- The settings sheet: construct list rows, From/To buttons, the square icon-only remove button (with a "Remove" tooltip), Average and Clear, and the property rows below it (in the order of the Settings section) render with Sandbox's theme (the heading underlined like the settings group headers, buttons as tall as a control, light and dark themes both readable), and selecting a row doesn't resize it.
- Primary fire runs the chosen action, the toolgun effect plays, and the crosshair turns red over the map and over another player's prop (second client).
- The Undo key (and the undo history menu) puts the prop back, with the "Align …" title.
- Refusal toasts: aiming at another player's prop in a multiplayer game shows "That isn't yours" (needs a second client; the host also re-checks the networked object that actually moves, which a host-run test can't refuse because the host may move anything).
- The rate limit as a player feels it: clicking normally is never refused, while holding a macro on the toolgun shows "Slow down a little".
- A second client sees the prop move; the owner's construct copy arrives over the network (`ReceiveConstructs`).
- A second client leaving: their undo markers are removed by the first Align request once 5 seconds have passed since the last check (pruning, its schedule and the empty-list guard are tested with made-up player ids).
