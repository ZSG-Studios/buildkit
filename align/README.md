# Align

**Needs the [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806). It no longer loads in normal Sandbox.**

[Workshop release](https://steamcommunity.com/sharedfiles/filedetails/?id=3858907548) · [Workshop DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860466968) · [Release collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535585) · [DEV collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535472) · [API guide](Docs/Architecture.md) · [Host permissions](Docs/Architecture.md#host-permission-hook) · [Changes](CHANGELOG.md)

Subscribe to the Sandbox Extender and this addon, then start the Sandbox Extender instead of Sandbox. Tool settings and presets you
saved in normal Sandbox stay on your PC but don't show up there.

Playing with friends? Use the same edition on the host and clients, and disable the DEV version of this addon before
enabling Release. Use DEV to test upcoming changes on a separate save.

Move, rotate and mirror props precisely using points, lines and planes.

Part of [Buildkit](../README.md). Behaviour follows ACF-Team/precision-alignment (MIT, credited in `THIRD_PARTY_NOTICES.md`).

## Use
Open **Q → Tools → Building → Align**. You build *constructs* (points, lines and planes) with secondary fire, then primary fire moves a prop using them. The crosshair dot turns red over the map, over players and over props that aren't yours.

| Input | Does |
|---|---|
| Primary | Run the action chosen in *Primary does* on the prop under the crosshair |
| Secondary | Pick a construct of the kind chosen in *Secondary picks* |
| Reload | Clear every construct and unfinished pick (shown only when there is something to clear) |

**Picking.** You can pick on anyone's prop or on the map. Constructs picked on a prop move with it. Some picks take several clicks (a midpoint, a line through 2 points, a plane through 3 points); the secondary hint then asks for the next one ("Pick 2nd point", "Pick 3rd point"), and switching *Secondary picks* mid-way starts over.

**Actions.**
- **Move point to point**: moves the prop so the *from* point lands on the *to* point.
- **Align line to line**: turns the prop so the *from* line points along the *to* line, and (with *Move onto the line*) slides it onto that line. *Reverse direction* points it the other way.
- **Rotate around line**: turns the prop around the *from* line by *Rotate angle*.
- **Mirror across plane**: reflects the prop's position and facing across the *from* plane.
- **Snap to grid**: puts the prop's origin on the grid, and its angles on *Step °* (0 keeps them).
- **Offset**: moves by *Move by* and turns by *Turn by*, along the prop's axes or the world's (*Relative to*).
- **Nudge move / Nudge rotate**: one *Move step* along, or one *Turn step* around, *Direction*.

**Construct list.** The settings sheet lists your constructs above the settings. **From** or **To** on a row makes the action use that one; the constructs in use are outlined in the list and drawn in the accent colour in the world. The header has **Average points** (adds a point at the average of all points) and **Clear**, and each row has a remove button.

Every action is one undo entry: undo puts the prop back exactly where it was.

## Settings
**Pick**
- **Secondary picks**: hit position, bounding-box centre, nearest bone, nearest attachment, midpoint (2 clicks); line through 2 points (pointing from the first to the second), line along the hit normal; plane at the hit normal, plane through 3 points.

**Action**
- **Primary does**: the action above.
- **From (0 = auto)**, **To (0 = auto)**: 0 means automatic (the first construct of the right kind, then the next one); a number picks that row of the list.

**Lines**
- **Move onto the line**, **Reverse direction**: for *Align line to line*.
- **Rotate angle**: degrees per click for *Rotate around line* (-180 to 180).

**Grid**
- **Grid size**: units (0.125 to 64).
- **Step ° (0=keep)**: degrees the angles snap to (0 keeps them).

**Offset**
- **Move by**, **Turn by**: the offset per click. Each move axis stops at 512 units, each angle at 180 degrees.
- **Grid Lock**: snaps the offsets to a move step (up to 32 units) and a turn step (up to 90 degrees). The editor has step buttons and a button that zeroes all six offsets.
- **Relative to**: *Prop* uses the prop's own axes, *World* the world's. Also used by the nudges.

**Nudge**
- **Direction**: forward, back, left, right, up or down.
- **Move step**: units per *Nudge move*.
- **Turn step**: degrees per *Nudge rotate*.

## Game exclusions

At game startup, call `AlignGameItems.Exclude( new[] { "mirror", "rotate" } )` on the host and all clients to remove those actions. Other action IDs are `move`, `lines`, `snap`, `offset`, `nudge_move` and `nudge_rotate`. Use `align` to disable the whole tool, including construct picks and edits. IDs are exact and additive for the script lifetime. Without exclusions nothing changes.

Sandbox still lists registered tools. A disabled Align shows an unavailable message. With individual exclusions the sheet offers only allowed actions. Choose an allowed action if a saved preset used a blocked one. The host checks again before moving the prop. Existing undo entries remain usable.

For a temporary rule, use `AlignGameItems.Restrict( new[] { "mirror" } )` and keep the returned action. Call it when the rule ends. Other restrictions stay in effect. Reopen the settings sheet after a rule change to refresh the choices. See the [game exclusions API](Docs/Architecture.md#game-exclusions).

## Limits
The server decides. `AlignPolicy` sets the most constructs per player (32), how far a pick may be (1024 units), the largest move per action, offset and grid sizes, how many picks, actions and list changes a player may send per second (10; more shows "Slow down a little"), and how many the whole server takes in one step (8) and how much host time all of a step's requests together may spend (2 ms; past either, "The server is busy: try again"). Ownership comes from the host game: you can only move props you're allowed to.

## Performance and limits
Align does its work at the moment of a request, never every tick, so its cost is per click: one pick, one average or one single-object move. It has no runner, no queue and no time lane of its own. Every budget lives in `AlignPolicy` (host only; `Reset()` restores these defaults):

| Budget | Scope | Default | Protects |
|---|---|---|---|
| `MaxRequestsPerSecond` | per player | 10 (0 = off) | The host from a macro sending picks, averages, actions and list changes every frame. With 64 players that is at most 640 requests a second, each one move or pick. |
| `MaxRequestsPerTickTotal` | server-wide, per step | 8 (0 = off) | The host step from 64 players clicking at once. Without it, 64 players at 10 a second could land 640 requests between two steps; with it, at most 8 run and the rest are refused "The server is busy: try again" (the player clicks again). Requests arrive between fixed steps, so the count is per host time stamp (`Time.NowDouble`). |
| `RequestsMsPerTick` | server-wide, per step | 2 ms (0 = measure only) | The host step from expensive requests: all the requests of one step together may spend this much host time. The step's first request always runs, so a step costs at most this plus one request (about 2.6 ms on harness numbers). Past it the rest are refused "The server is busy: try again", like the count cap, and a request it refuses takes no count slot. Also per host time stamp (`Time.NowDouble`). |
| `MaxConstructs` | per player | 32 | Memory and the size of the construct list copy sent to the owner after each change. Never above 256 (`AlignConstructCodec.MaxItems`), the most the owner's copy reads; a client also ignores a copy longer than `MaxLength` characters. |
| `MaxUndoMarkers` | per player | 128 | Hidden undo marker objects one player can leave behind. Matches Sandbox's undo history (128 steps), so every undo entry still in a player's history works. |
| `MaxUndoMarkersTotal` | server-wide | 4096 (0 = off) | Hidden marker objects on the whole server. 64 players at full history would be 8192; past the total the oldest marker on the server goes first, whoever made it, so players building in turn share it evenly. |
| `MaxReach`, `BoundsSlack`, `MaxMoveDistance`, `MaxOffset`, `MinGrid`/`MaxGrid` | per request | 1024, 16, 512, 512, 0.125/64 | Client values: a modified client can't pick far away or throw a prop across the map. |
| Departed-player check | server-wide | every 5 s (`AlignRateLimit.PruneInterval`) | Request times and undo markers of players who left, without reading the player list on every click. |

Align's bound per step is the two caps together, not one of the lanes in Buildkit's 8 ms total (40% of a 20 ms tick at 50 Hz, see [Rules](../Docs/Rules.md)): at most `MaxRequestsPerTickTotal` (8) requests, and at most `RequestsMsPerTick` (2 ms) of host time for all of a step's requests together, whichever runs out first. The step's first request always runs, so the worst Align step is 2 ms plus one request, about 2.6 ms on harness numbers. Measured in the harness (`AlignRequestCostTests`): a move (with its undo marker) took at most 0.11-0.16 ms, and the slowest request, a nearest-bone or nearest-attachment pick on the citizen model, 0.33-0.62 ms; 34 mixed requests in one step averaged about 0.13-0.18 ms each. So with the time cap off (0), the counted worst step is `MaxRequestsPerTickTotal` times the slowest request: 8 x 0.62 = about 5 ms when every request is a model-point pick, about 1-1.5 ms for ordinary moves and picks. Every admitted request is timed into `AlignServerHost.Meter()` (the "Requests" lane, limited by `RequestsMsPerTick`, plus the slowest request of each kind), so a host can read Align's real cost on its own server. Model-point picks stay under 1 ms without a cache: they walk the model's bones or attachments, which the engine already holds.

Costs, as built:
- **A move** lists its undo marker in per-player and server-wide first-in first-out queues (`AlignServerHost.Undo()`), so trimming the oldest pops from the front instead of scanning the scene. Measured in the harness (`AlignUndoScaleTests`): a move with 2048 markers listed (64 players x 32) took 0.018 ms, against 2.7 ms for one scene scan of those markers, which every move used to do and then sort.
- **An undo by anyone** (a 500-object paste included) reaches one Align listener, which looks up each removed object in a dictionary. Before, every marker on the server was its own listener and searched the event's object list.
- **Markers** hang under one hidden, unsaved, unnetworked `align undo` object per scene, so they add one object to the scene's top level, not one per action.
- **Pruning players who left** walks the players that have markers, not the scene.

## Known limits
Accepted trade-offs, with why:
- **Mirroring keeps props the right way out.** Mirror reflects the prop's origin and its forward and up axes, and works out left from those, so the result is a proper rotation and the model isn't turned inside out. It doesn't copy precision-alignment's per-model exception table, so an asymmetric prop may need a manual 180 degree turn after mirroring.
- **A prop someone is holding may jump back.** The host moves the prop by setting its transform. If a client owns the prop's network state at that moment (for example while holding it with the physgun), that client can overwrite the move.
- **Bones only on animated models.** The nearest-bone pick reads bones from `SkinnedModelRenderer`. A prop drawn with a plain `ModelRenderer` gets "That model has no bones".
- **Undo uses hidden markers.** Sandbox's undo removes objects, so each action makes one hidden, unsaved, unnetworked marker object that puts the prop back when its undo entry runs. A player keeps at most `MaxUndoMarkers` (128, Sandbox's undo history length); when a player leaves, their markers are removed by the first Align request after the next 5-second check.
- **On a full server, old Align moves can stop being undoable.** The server keeps at most `MaxUndoMarkersTotal` (4096) markers; past it the oldest goes, so with many players each building a lot, a player's oldest Align moves may undo as nothing (Sandbox skips the empty entry). The per-player default stays at 128, not lower, so a quiet server keeps the whole undo history; a host game that wants a tighter bound lowers either value.
- **Undo markers are still scene objects.** Sandbox's undo can only remove objects, so each undoable action needs one; they are grouped under one hidden root, but whole-scene walks (`scene.GetAllObjects`) still visit them, at most `MaxUndoMarkersTotal`.
- **Players who left are only forgotten when the player list can be read.** The host looks for players who left (their request times and undo markers) at most every 5 seconds, not on every request, to avoid work per click. It reads `Connection.All`; when a game hides that list (it comes back empty) or the list doesn't hold the player asking, nothing is forgotten, because forgetting everyone would break the undo of every earlier Align action. Leftovers are bounded: each player keeps at most `MaxUndoMarkers` markers and a few request times.
- **A busy server refuses some clicks.** When more than `MaxRequestsPerTickTotal` (8) requests reach the host between two steps, or the requests of one step together spend more than `RequestsMsPerTick` (2 ms) of host time, the rest are refused "The server is busy: try again" rather than queued, so a click can need repeating on a crowded server. Who gets in is first come, first served within the step; the per-player limit (10 a second) keeps one player from taking every slot for long. Both caps are fixed, not adapted to how loaded the server is (adaptive budgets wait for frame-pacing data from a real 64-player server), and the tests drive them directly, not over real frames.
- **Anything else that is flagged `NotSaved` can't be aligned, whoever flagged it.** A root flagged `NotSaved` that Align didn't make is refused "Aim at an object" for picks and actions. That is wider than removal queues: a prop waiting in another Buildkit addon's queue and a Circuit chip hologram, but also any third-party or host-game object flagged `NotSaved` for its own reasons (a hidden helper, a preview, an effect rig). Align can only see the flag, not who set it, so everything that isn't Align's own (its `align_undo` markers) or the map is refused rather than moved or picked by mistake.
- **The undo marker reset destroys at once.** `AlignServerHost.Undo().Clear()` destroys every marker with `DestroyImmediate`. It is a test and host-reset path, never called by a request or a tick, and it touches at most `MaxUndoMarkersTotal` (4096) hidden, unnetworked markers.
- **List changes share the request budget.** Removing or clearing constructs counts against the same per-second limit as picks and actions, so holding reload on a macro is refused like any other spam.
- **Ownership refusal can't be tested on one machine.** The host may move anything, so "That isn't yours" is only seen with a second client (see below).

## Not automated
These need a real mouse and keyboard; check them by hand in the Sandbox Extender:
- Secondary fire picks on the object under the crosshair and the world drawing (crosses, arrows, plane squares) appears on screen, with the source/target in the accent colour. (Which lines are drawn, and their colours, is tested; that the overlay shows them is not.)
- During a multi-click pick (midpoint, line through 2 points, plane through 3 points) the secondary-fire hint changes after each click: "Pick 2nd point", then "Pick 3rd point" for planes, then back to "Pick point" / "Pick line" / "Pick plane" once the construct is made. Switching *Secondary picks* mid-way starts over.
- The settings sheet: construct list rows, From/To buttons, the square icon-only remove button (with a "Remove" tooltip), Average and Clear, and the property rows below it (in the order of the Settings section) render with Sandbox's theme (the heading underlined like the settings group headers, buttons as tall as a control, light and dark themes both readable), and selecting a row doesn't resize it.
- Primary fire runs the chosen action, the toolgun effect plays, and the crosshair turns red over the map, over players and over another player's prop (second client). (The crosshair rule, `AlignTool.CanAim`, and the reload hint are tested; that the HUD shows them is not.)
- The Undo key (and the undo history menu) puts the prop back, with the "Align …" title.
- Refusal toasts: aiming at another player's prop in a multiplayer game shows "That isn't yours" (needs a second client; the host also re-checks the networked object that actually moves, which a host-run test can't refuse because the host may move anything).
- The rate limit as a player feels it: clicking normally is never refused, while holding a macro on the toolgun shows "Slow down a little".
- The server-wide cap with real clients: many players clicking in the same frame on a `-joinlocal` server see "The server is busy: try again" past 8 requests per step (the cap, its count and its refusal are tested with 64 simulated owners below the request layer; real clients, frame pacing and a 64-player run are not).
- A second client sees the prop move; the owner's construct copy arrives over the network (`ReceiveConstructs`), and only from the host: it is `[Rpc.Owner( NetFlags.HostOnly )]`, which the engine enforces between machines, so a one-machine test can't send it from another client (the decode caps it relies on are tested).
- A second client leaving: their undo markers are removed by the first Align request once 5 seconds have passed since the last check (pruning, its schedule and the empty-list guard are tested with made-up player ids).
