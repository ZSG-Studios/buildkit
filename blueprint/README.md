# Blueprint

[Workshop release](https://steamcommunity.com/sharedfiles/filedetails/?id=3858906846) · [Workshop DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860467821) · [API guide](Docs/Architecture.md) · [Host permissions](Docs/Architecture.md#host-permission-hook) · [Changes](CHANGELOG.md)

Enable one version per session. Use DEV to test upcoming changes on a separate save.

Copy, save, share and paste whole contraptions, including their wires and chips. Built on Sandbox's
own Duplicator: a blueprint is the Duplicator's dupe format plus the spot it was copied from.

Part of [Buildkit](../README.md).

## Use
Open **Q → Tools → Building → Blueprint**.

| Input | Does |
|---|---|
| Secondary | **Copy.** Normally, the aimed object and everything welded, roped, no-collided, linked or wired to it. With *Copy an area* on, every spawned object whose origin is inside the blue box around the aim point (and, with *Area takes connected*, everything connected to those). Only objects you may change are taken. |
| Primary | **Paste** the blueprint you hold, at the ghost. |
| Reload | **Clear** the blueprint you hold. |

The ghost shows where the paste goes: white when it can go there, red when it can't. It turns with your
view and rests on the surface you aim at. The tool's status line shows how many objects you hold (*40*).
A paste comes in a few objects per tick: the Paste hint reads *Pasting* and the status line *12/40* until
it's done, and a notice says when it is. A copy is made over a few ticks after you ask (the Copy hint
reads *Copying* and the status line *12/500* until it is), then comes back from the server with the status
line showing its progress (*50%*). The whole paste is one undo entry: one undo removes all of it, even
mid-paste.

### Pasting Circuit builds

A combined input keeps its mode and the wires from each copied source. For example, a **Sum** input
fed by two constants adds the two pasted values. Changing either pasted constant leaves the original
build alone. Wire labels keep their text, even when the text matches an object ID.

If a game [excludes a part](Docs/Architecture.md#game-item-exclusions), the host can refuse the entire
build, including a part nested inside another object. Your saved file stays intact. If Blueprint reports
an incompatible wire format, check the original connections for duplicate endpoints or conflicting
input modes and make a fresh copy.

## Settings
Under the browser in the tool's settings sheet, in this order:
- **Copy an area**: copy the box around the aim point instead of the aimed object. **Area size**: the box edge. **Area takes connected**.
- **Paste frozen**: every pasted body starts frozen (on by default).
- **Paste at original position**: put it back exactly where it was copied, wherever you aim.
- **Keep constraints**: keep welds, ropes, no-collides and other joints (on by default). Wires are always kept.

## Browser
The top of the tool's settings sheet is a file browser for your blueprints, kept on your machine in
`data/blueprint/` (folders inside it are folders in the browser).
- Type a folder name and press **New folder** to create and open it. Type a blueprint name and press **Save** to save the held copy there.
- Click a folder to open it or **Up** to go back. Scroll long lists with the wheel or drag the scrollbar. Click a blueprint to select it.
- To organize an existing save, select it, press **Move**, open the destination folder and press **Move here**. **Cancel** returns to the original selection.
- **Load** holds the selected blueprint and sends it to the server, which tells you when it's ready.
- **Rename** gives the selected blueprint the typed name. **Delete** takes two clicks: the first turns the button
  into *Click again to delete* for three seconds, and a second click then removes the selected blueprint (any
  other button, or choosing something else, cancels it). With no blueprint selected inside a folder, Delete
  removes that folder, only when it is empty, and goes up.
- **Copy text** puts the selected blueprint's text on the clipboard, to share it anywhere.
- Put a Sandbox Duplicator JSON file with the `.dup` extension in `data/blueprint/`. Open the destination folder, press **Import .dup** and select the file. The original stays in place. Existing saves are never overwritten by import or move.

## Limits
The server sets them (`BlueprintPolicy`): 500 objects and 8 million characters of text per blueprint, at most
2000 objects counting every child, a 1 second wait between pastes, half a second between copies and a second
between loads, at most 100 downloadable packages per blueprint, pastes within 8192 units of you (every pasted
object, also at the original position) and area copies centred within 8192 units, and no pasted object scaled
more than 100 times.

### When several players paste
Each player can have one paste in progress. The server shares its work budget across players
and pauses new paste work on overloaded steps. Small builds can finish right away. The two-minute
limit starts when you request a paste and includes time in the queue. If time runs out or you leave,
the server cancels that paste and removes any partial build.

Undo hides queued objects immediately. The server works through removals as capacity allows,
aiming to finish within two minutes. If the server stays overloaded, cleanup continues safely
instead of discarding objects or forcing all remaining work into a single step.

### Transfers
A copy comes back, and a load goes up, at a steady pace (256k characters a second), so a big blueprint takes
a few seconds; you copy again once the last copy has arrived ("Your last copy is still arriving"). When the server holds too much
for everyone, a copy or load is refused for a moment ("The server is busy, try again soon").
A loaded blueprint becomes yours (ghost and Paste hint) only once the server accepts it; if you load two
quickly, you end up holding whichever the server accepted last. Objects the Duplicator never copies
(map geometry, players, cameras, sky, post-processing, action graphs, ...) are skipped when copying and refused when pasting.
Building blocks paste only for players who may build (Sandbox's Building Blocks setting), and their models
are built before the paste starts, like the Duplicator's.

## Performance and limits
Every budget is a `BlueprintPolicy` field a host game can change; `Reset()` restores these defaults. They keep a
server with many players (64 and more) building at once smooth: no player's action can stall a tick, flood the
network or fill the host's memory, and busy moments queue work instead of refusing it.

**Time lanes.** Blueprint's host work runs in three fixed time budgets per fixed step (Buildkit's total is 8 ms per
step, 40% of a 20 ms tick at 50 Hz, see `Docs/Rules.md`): the **Paste lane** (`PasteMsPerTick` 1.5 ms), the
**Copy lane** (`CopyMsPerTick` 1.0 ms) and the **Removal lane** (`RemovalMsPerTick` 0.5 ms). Work is cut into
items. The host checks available time before starting each item. An engine call already in progress
can run past the budget. Each item kind has a hard size, such as one walk
batch (the next roots looked at for their components), one read slice of at most `ReadSliceObjects` (8) objects,
one batch of up to `PastePerTick` roots brought in, the constraint switch-on of one paste, one re-send batch of
up to `ReleaseRootsPerTick` roots, one copy slice of `CopySliceRoots` (16) roots, one removed root. None of the
lanes does anything on a catch-up step (the engine running a second step in one frame), so an overloaded server
never doubles Blueprint's work. Turns go round by owner: a player with three pastes queued gets one turn per
round, like everyone else.

**Paste when there is room.** The host uses the current fixed interval. Paste work waits on catch-up
steps, after a gap of at least 1.5 intervals or when the previous fixed step took at least 80% of
the interval. It also waits if the current elapsed time plus the estimated cost of the next batch
would reach that 80% threshold. Estimates use recent observations when available. A first call
can still be expensive. Copy and removal lanes also defer work on overloaded steps. Small pastes can finish as soon as there is room. The 120-second deadline
includes waiting in the queue. On timeout the host stops the paste and cleans up partial work.

**Copy and paste are asynchronous.** The paste request only checks (shape, reach, spawn rules, allowances) and
puts the paste in line; nothing is read in the RPC, and the status line shows *n/m* as it comes in. The copy
request only checks and selects; nothing is serialized in the RPC either. The copy is made in the Copy lane, a
slice of `CopySliceRoots` roots a step (several players' copies take turns), written from the per-slice JSON as
it goes, and at its end the same checks run as before, the blueprint is held and its download starts. A second
copy waits while one is being made ("Your last copy is still arriving").

**Every undo shares the removal budget.** Undo, cancel and discard all queue roots. They are hidden immediately (`NotSaved`, disabled with
everything under them, out of every selection), the undo-history entry goes as usual and the next undo reaches
the older entry at once. The Removal lane rotates between owners. Each owner's oldest batch goes
first, newest root first within that batch. The lane keeps the existing object and time budgets.
The host tracks a 120-second cleanup target. Overdue work stays queued under sustained load
so a deadline never forces a burst of destruction or leaves abandoned roots.
32 roots or more show a "Removing n objects" notice. They still count toward Sandbox's prop limits until gone.

| Field | Default | Scope | What it protects |
|---|---|---|---|
| `PasteMsPerTick` | 1.5 ms | server, per step | The Paste lane: reads, roots brought in, constraint switch-ons and re-sends of all pastes together. 0 or less lifts it. |
| `CopyMsPerTick` | 1.0 ms | server, per step | The Copy lane: copies serialized, walked and checked, of all players together; one slice of `CopySliceRoots` roots per copy per step. 0 or less lifts it. |
| `CopySliceRoots` | 16 | per copy, per step | Roots one copy serializes in a step. |
| `ReadSliceObjects` | 8 | per read batch | Objects, children counted, one paste read (deserialize) batch takes. Components are read in reference order and packed into batches of this size; one bigger alone is read alone. |
| `MaxGroupObjects` | 24 | per component | Objects, children counted, a component of roots that refer to each other in a cycle may hold; a bigger one, or one root alone with more, is refused at copy and paste ("too connected"). 0 or less lifts the cap. |
| `RemovalMsPerTick` | 0.5 ms | server, per step | The Removal lane: queued roots removed, then the undo-bundle sweep in what is left. An undo's own burst draws from the same window. |
| `RemoveObjectsPerTick` | 64 | server, per step | Objects removed per step, children and link partners counted; a single oversized root can advance on an admitted step. |
| `MaxObjects` | 500 | per blueprint | Roots one copy, upload or paste may hold. |
| `MaxTotalObjects` | 2000 | per blueprint | Objects counting every child; checked on the JSON before any reading. It also bounds the largest group read in one go (Known limits). |
| `MaxChars` | 8,000,000 | per blueprint | Text size of one transfer. |
| `ChunkChars` | 16,000 | per chunk | Size of one transfer RPC. |
| `PastePerTick` | 4 | per paste, per tick | Roots one paste spawns in a tick (and in one item). |
| `PasteObjectsPerTick` | 64 | per paste, per tick | Objects (children counted) one paste spawns in a tick; a bigger root still comes in, alone. |
| `ServerPasteObjectsPerTick` | 32 (was 256) | server, per tick | Objects all pastes bring onto the network together, a network-create cap beside the Paste lane; the first root can exceed the object allowance on an admitted turn. |
| `PrepareObjectsPerTick` | 8 (was 16) | server, per tick | Objects read (deserialized) or walked for pastes in a tick, beside the Paste lane. Roots that refer to each other are one group, read together; other roots are read a few per tick. The first read may exceed the object allowance on a healthy step. A deferred read retains its place. Reading costs about 0.55 to 0.7 ms per object (`BlueprintCostTests`, `integration/Docs/Scale.md`). |
| `ReadObjectsPerMinute` | 4000 | per player, per minute | Objects one player's pastes may make the host read, refilled steadily; a full allowance holds a minute's worth. A paste over what is left is refused ("Slow down a little"); a blueprint bigger than the whole allowance pastes once it is full. |
| `ServerReadObjectsPerSecond` | 400 | server, per second | Objects read for all pastes together; reads wait, oldest first, while it is spent. It saves up to `MaxTotalObjects`, so the largest group can always be read, and bounds how often one can be: one 2000-object group every 5 seconds. |
| `ReleaseRootsPerTick` | 8 | per paste, per tick | Roots re-sent to clients after a paste switches its constraints on; each root is re-sent once, however many joints it holds. |
| `MaxRunningPastes` | 8 | server | Pastes spawning at once; later ones queue ("queued") and start oldest first. |
| `TransferCharsPerSecond` | 262,144 | per player, each way | Copy downloads are paced by the host; uploads are paced by the tool, and the host refuses faster ones ("too fast"). |
| `ServerTransferCharsPerSecond` | 4,194,304 | server | All copy downloads together, round-robin one chunk per player per turn; it also sets how many players upload at once (rate over per-player rate: 16). |
| `MaxHeldCharsTotal` | 64,000,000 | server | Characters the host keeps for all players' held blueprints and uploads. |
| `CopiesPerSecondTotal` | 8 | server, per second | Copies (whole-contraption serializations) the host makes in any one second. |
| `CopyObjectsPerSecondTotal` | 1000 | server, per second | Root objects all copies together serialize; it saves up to `MaxObjects`, so the largest copy always fits a full allowance. A copy over what is left is refused ("The server is busy"). A 500-prop copy costs about 55 ms. |
| `CopyCooldown` | 0.5 s | per player | Time between copies; a copy also waits for the player's last download. |
| `PasteCooldown` | 1 s | per player | Time between pastes. |
| `UploadCooldown` | 1 s | per player | Time between loads. |
| `MaxPackages` | 100 | per blueprint | Cloud packages one upload makes the host install. |
| `MaxPasteDistance`, `MaxCopyDistance`, `MaxAreaSize`, `MaxScale` | 8192, 8192, 4096, 100 | per action | Reach and size, checked on the JSON before reading. |

Other bounds without a setting: a whole paste is one undo-history update (a bundle holds its roots), and one
undo listener serves every bundle, so an undo by anyone costs one lookup per object it removes, whatever the
number of bundles; bundles are checked up to 64 roots per step for emptiness, 16 at a time inside what is left
of the Removal lane; departed players' blueprints, uploads and
downloads are freed within a second; a reference from a paste to the rest of the scene is checked against one
snapshot of the scene's ids, kept up to 2 seconds and shared by every paste, and walked again at most once per
tick, only for an id it hasn't seen (an id found absent once is remembered); a held blueprint is walked for
its groups once, by its first paste, within the read budget; connected copies share one index of the scene's
joints, built again when the scene's joint count changes or after a second; a copy stops as soon as it passes
`MaxObjects`. The host's checks after the last read (real numbers, reach, scale) use what was measured group by
group while reading, so they no longer walk the whole paste in one item.

The worst a player can make one step cost is one read item, and every read is bounded: a slice of at most
`ReadSliceObjects` (8) objects at about 0.55 to 0.7 ms per object, or a component that can't be split (a cycle
of roots referring to each other) of up to `MaxGroupObjects` (24) objects, about 13 to 17 ms. Anything more
tightly connected than that is refused before anything is read ("too connected", `MaxGroupObjects`). A server
wanting smaller worst cases lowers both; a host allowing bigger contraptions raises `MaxGroupObjects` and gets
the bigger single read with it. `ServerReadObjectsPerSecond` and `ReadObjectsPerMinute` still bound how often
anyone can make the host read at all.

Historical measurements before the current scheduling changes (single editor machine; `Tests/BlueprintCostTests.csx`, `BlueprintCopySliceTests`,
`BlueprintBudgetTests`, `BlueprintUndoSliceTests`, `BlueprintPasteRequestTests`), warm unless said:
- 500-prop copy: the RPC (checks and area selection, nothing serialized) 8 to 22 ms warm depending on how
  full the scene is; before, the whole copy was serialized in the RPC: 48 to 52 ms for the same 500 props.
  The Copy lane then serializes 32 slices of 16 roots over 63 steps (a step serializes one slice or walks
  one batch of the merged blueprint for its groups) and holds the blueprint at the end: at 50 Hz the
  download starts about 1.3 s after the request. The slowest step is the last one, which joins the slices
  and writes the whole text, 8 to 13 ms warm (Known limits: it grows with the copy); the slice and walk
  steps stay within the 1 ms limit plus one item, and halving `CopySliceRoots` (8, measured) does not
  lower the slowest step, only doubles the wait. A 500-prop paste request afterwards: about 12 ms, of
  which about 10 ms is the one-time shape read of the blueprint (cached on the clip).
- A 500-prop paste of loose props under the default lanes: 251 steps, 1.9 ms per step on average, the
  slowest warm step 5.5 ms, the largest single item 5.4 ms (one read slice of 8 objects). Before the
  sliced reads, the same paste's worst tick was 20.5 to 22.2 ms, and a 500-prop welded group was read in
  one 334 to 357 ms tick. The first step after a script load compiles the runner's code once: about 270 to
  300 ms, cold only.
- Eight players each pasting 20 props (a driven clock, 0.2 ms per item): every owner's first read in the
  first step, and every step within its limit plus its largest item. On the real clock: 31 steps to read
  eight 20-root pastes, worst step 5.2 ms, largest item 5.1 ms.
- Undo of a 200-prop paste: the undo call 4.6 to 4.8 ms (Sandbox's undo plus the hand-over, about 1.1 ms for
  200 roots, plus the burst within the Removal window); the rest removed over 3 to 4 steps, 0.6 to 0.8 ms of
  Removal time in all. Before, the undo frame destroyed every root at once: 4.1 to 7.6 ms warm and 61.6 ms cold
  for 500 props, then up to 16.5 ms in the next frame's real destroy.
- Shape check 2.8 ms for 500 props, a scene-id snapshot of about 2,500 objects 37 ms, then 200 lookups
  0.5 ms, joint index 1.3 ms.

## Known limits
Accepted trade-offs, with why:
- **The ghost is drawn on your machine.** It is white where your aim and the blueprint allow a paste, but
  the server checks more (reach of every object, scale, your spawn limits, Building Blocks), so a white ghost
  can still be refused. Checking all of that while aiming would mean asking the server every frame. What the
  tool can know is shown: the ghost and crosshair turn red while your paste is running, and at the original
  position when the server turned that off.
- **A new load replaces the one coming in.** A player has one upload at a time; starting another drops the
  first rather than refusing, as before. The host bounds uploads by the per-player rate (faster chunks are
  refused, "too fast") and by how many players upload at once, not by a separate server-wide bucket.
- **Copy reach.** The 8192-unit copy limit bounds only the centre of an area box (the box reaches half its
  size past it), and *Area takes connected* follows links to objects at any distance, as a connected copy
  does. Everything copied still has to be yours. A server wanting a hard copy radius lowers the area size.
- **Blocked components are found after reading.** Sandbox's Duplicator checks the JSON for blocked type names;
  scripts can't read type names, so Blueprint reads the objects switched off with scripts disabled and checks
  their components. Blocked components' property setters still run during that read. Game-specific action
  graph classes that don't derive from Sandbox's `SimpleActionComponent` are not caught.
- **Undo listeners see a bundle.** A paste of several roots is one undo entry holding a hidden, never-networked
  `BlueprintUndoBundle` (Sandbox sends the whole undo history each time an object joins an entry, so one object
  per paste means one update). A game reading `Global.IUndoEvents` objects reads the roots from the bundle's
  `Members`. A one-root paste still adds the root itself.
- **The status line is numbers only** (*40*, *50%*, *12/40*): Sandbox shows status text as it is, and scripts
  can't translate words. The Paste hint reads *Pasting* during a paste.
- **Loading and Reload aren't tool actions.** Sending a blueprint to the server or dropping it changes nothing in the
  world, so a host game's tool-action rules see copies and pastes but not loads or Reload.
- **Loading twice within a second drops both.** A load refused for the one second wait also drops the upload
  already coming in, so loading two files within a second leaves you holding neither ("Slow down a little").
  Keeping the first would mean the host tracks two uploads per player at once; loading again after a second works.
- **A cycle of roots is read in one batch.** The engine resolves a reference to a root read in an earlier
  batch (`BlueprintSplitReadTests`: a weld's body, a Circuit-style component wire), so pastes are read in
  reference order, a slice of at most `ReadSliceObjects` (8) objects at a time, and only roots that refer to
  each other in a cycle - a link pair, a wire loop - have to go in one batch, however big. A cycle bigger
  than `MaxGroupObjects` (24) objects, also one single root holding more objects than that, is refused at
  copy and paste with "too connected" instead of being read as one unbounded item. A host whose contraptions
  need more raises the cap and takes the bigger read with it. The walk that finds the components counts each
  root's objects only up to the cap, so a root with thousands of children is refused within the first few,
  not after walking them all.
- **A copy's last step writes the whole text.** The Copy lane serializes `CopySliceRoots` (16) roots a step
  and each slice's JSON as it goes, so no step writes the whole blueprint; at the end, one item joins the
  text and runs the checks. That item grows with the copy's size (about 1.6 million characters for
  `MaxObjects` 500), bounded by `MaxObjects` and `MaxChars`. The selection scan in the copy RPC looks at
  every root object in the scene (cheap checks first) rather than a physics query, which would miss objects
  without colliders. Connected copies share an index of every joint in the scene, built again when the joint
  count changes or after a second: a joint whose body was changed in that second (same count) may be followed
  as it was, which only changes which of your own objects the copy takes.
- **Pastes report later.** Every paste is read on the steps after its request, after its tool action is
  posted, so the post-action lists no created objects (host games see the roots through `ISpawnEvents` once
  read), and a refusal found when it is read (blocked object, reach of what was read, spawn rule) arrives as a
  notice instead of the tool's answer.
- **Removal is spread, not free.** Roots handed to the removal queue still exist, hidden and frozen, for a few
  steps (about 0.1 s for a 200-prop undo), and still count toward Sandbox's prop limits until gone. The queue
  removes whole roots with `Destroy()`, because the engine's docs don't say `DestroyImmediate` sends the network
  destroy the same way: the Removal lane times only the call, and the real destroy lands at the start of the
  next frame, untimed, bounded by `RemoveObjectsPerTick`. The undo call itself still pays Sandbox's own undo
  and the hand-over (marking each root, about 1.1 ms for 200). A script reload loses the queue (development
  only): its roots stay hidden until the scene ends. Sandbox's own bulk removals (cleanup, a player leaving,
  Duplicator undo) stay one-frame.
- **A root flagged NotSaved by anyone is out of reach.** Selections never take a root on its way out of the
  world (waiting in Blueprint's removal queue, or flagged `NotSaved`), and a copy aimed at one is refused
  ("Aim at an object"). That also means a prop another mod or the host game flags `NotSaved` for its own
  reasons can no longer be copied or pasted there - Blueprint can't tell why a root is `NotSaved`, only that
  removing it would never be saved.
- **A paste's constraints switch on together.** Once every root is in, all of a paste's joints switch on in one
  item, so bodies are never joined to some and not others; for a paste with hundreds of joints that item is
  the biggest after a read.
- **Fixed budgets and load checks.** Each lane keeps its own time allowance. Catch-up, a long previous step or too little room for the next paste batch can defer work. First-use compilation can still cause a hitch.
- **Scene references use a snapshot.** Scripts can't look an id up in the scene's directory, so references
  from a paste to objects outside it are checked against a snapshot of the scene's ids (only when a paste
  refers outside itself; model and material ids are skipped). The snapshot is shared for up to 2 seconds; an
  id it doesn't hold walks the scene again (once per tick at most) and is then remembered as absent, which is
  safe because object ids are new random ids nobody knows before the object exists. An object made later in
  the same tick as a walk is missed, but no blueprint can hold its id yet.
- **A queued paste needs your toolgun.** A paste that waited in line is read later and its undo entry is made
  then, through your toolgun. If you died or put the toolgun away before that, the paste is dropped ("Paste
  dropped: keep the toolgun out until it starts") rather than leaving objects you couldn't undo: scripts can't
  reach Sandbox's undo history without the tool.
- **The memory cap counts characters.** `MaxHeldCharsTotal` sums blueprint text; the parsed form the host
  also keeps costs several times more, so the real memory is a multiple of the cap.
- **Re-sending after a paste only matters online.** The constraint release re-sends each networked root
  once, spread over ticks; in a single-player game nothing is sent.
- **Circuit is optional.** Blueprint's standalone tests use a wired stand-in. The [combined wire integration test](../integration/Tests/BuildkitCombinedWireTests.csx)
  uses real Circuit parts to check saved connections and independent signal changes after paste.

## Not automated
These need real mouse and keyboard in a running game; check them by hand after changes:
- Toolgun inputs: secondary copies (aimed and area), primary pastes, reload clears; hints read Paste / Copy / Copy area / Clear, and Pasting during a paste.
- The ghost follows the aim and turns with the view, white when valid and red when not; *Paste at original position* shows it at the copy spot.
- The area box draws in the accent colour at the aim point and resizes with *Area size*.
- The crosshair turns red on someone else's object (connected copy) with prop protection on.
- The settings rows render under the browser, in order (Copy an area, Area size, Area takes connected, then Paste frozen, Paste at original position, Keep constraints), and changing one changes the tool (the automated test checks the rows' order and that the Copy an area switch changes the tool; this checks how they look and that the slider works).
- The status line shows the held object count, *n%* during a download, and *n/m* during a paste; the notice appears when the paste ends.
- Check the browser sheet at 16:9, 4:3 and 21:9. Verify localized labels and notices, folder navigation, Move and Cancel, selection, the name field, Copy text and Import .dup. With more than ten entries, drag the scrollbar and select the last file.
- Undo from the undo menu or key removes a whole paste in one step, also mid-paste (automated through `Player.RunUndo`, by hand through the real input). A big paste disappears over a few ticks with the "Removing n objects" notice, and on a second client the roots vanish too (the removal queue uses `Destroy()`; whether `DestroyImmediate` would network the same way needs a real `-joinlocal` client).
- A second client: copy and paste as a non-host (download and upload over the network), the upload limit refusal as a client, refusing someone else's prop with prop protection on.
- A 200-prop contraption with Circuit wires and a Chip: save, restart the map, load and paste queued.
- A client who disconnects mid-paste: the rest of the paste stops and what came in is removed.
- Several players pasting and copying big contraptions at once on a real server: pastes queue with the notice and start on their own, downloads arrive at a steady pace (*n%*), and nobody's frame rate stalls beyond the one-tick read of a paste. The automated budget tests drive the runner's steps directly; frame-driven runs and a real 64-player `-joinlocal` measurement aren't automated.
- Loading a file as a client when the server refuses it (for example over the object limit): no ghost or Paste hint appears.
- A contraption of curved building blocks: the paste waits for the block models, then comes in without a stall; with Building Blocks off for you, the paste is refused.
