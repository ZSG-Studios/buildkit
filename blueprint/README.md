# Blueprint

Copy, save, share and paste whole contraptions, including their wires and chips. Built on Sandbox's
own Duplicator: a blueprint is the Duplicator's dupe format plus the spot it was copied from.

Part of [Buildkit](../README.md). Status: Phase 3 (see [Docs/Plan.md](../Docs/Plan.md)).

## Use
Pick **Blueprint** from the toolgun's tool list (Building group).

| Input | Does |
|---|---|
| Secondary | **Copy.** Normally, the aimed object and everything welded, roped, no-collided, linked or wired to it. With *Copy an area* on, every spawned object whose origin is inside the blue box around the aim point (and, with *Area takes connected*, everything connected to those). Only objects you may change are taken. |
| Primary | **Paste** the blueprint you hold, at the ghost. |
| Reload | **Clear** the blueprint you hold. |

The ghost shows where the paste goes: white when it can go there, red when it can't. It turns with your
view and rests on the surface you aim at. The tool's status line shows how many objects you hold (*40*).
A paste comes in a few objects per tick: the Paste hint reads *Pasting* and the status line *12/40* until
it's done, and a notice says when it is. While a copy comes back from the server the status line shows its
progress (*50%*). The whole paste is one undo entry: one undo removes all of it, even mid-paste.

## Settings
Under the browser in the tool's settings sheet, in this order:
- **Copy an area**: copy the box around the aim point instead of the aimed object. **Area size**: the box edge. **Area takes connected**.
- **Paste frozen**: every pasted body starts frozen (on by default).
- **Paste at original position**: put it back exactly where it was copied, wherever you aim.
- **Keep constraints**: keep welds, ropes, no-collides and other joints (on by default). Wires are always kept.

## Browser
The top of the tool's settings sheet is a file browser for your blueprints, kept on your machine in
`data/blueprint/` (folders inside it are folders in the browser).
- Type a name and press **Save** to save the blueprint you hold; **New folder** makes a folder with that name.
- Click a folder to open it, **Up** to go back. Click a blueprint to select it (accent border and a check).
- **Load** holds the selected blueprint and sends it to the server, which tells you when it's ready.
- **Rename** gives the selected blueprint the typed name. **Delete** removes it. Folders delete only when empty.
- **Copy text** puts the selected blueprint's text on the clipboard, to share it anywhere.
- **Import**: paste blueprint text into the import field, type a name and press **Import** to save it in the open folder.

## Limits
The server sets them (`BlueprintPolicy`): 500 objects and 8 million characters of text per blueprint, at most
5000 objects counting every child, a 1 second wait between pastes, half a second between copies and a second
between loads, at most 100 downloadable packages per blueprint, pastes within 8192 units of you (every pasted
object, also at the original position) and area copies centred within 8192 units, and no pasted object scaled
more than 100 times. You run one paste at a time; when the server is busy your paste waits in line ("Paste
queued: 2 ahead of it") and starts on its own. A paste stops and is removed if you leave before it finishes.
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

| Field | Default | Scope | What it protects |
|---|---|---|---|
| `MaxObjects` | 500 | per blueprint | Roots one copy, upload or paste may hold. |
| `MaxTotalObjects` | 5000 | per blueprint | Objects counting every child; checked on the JSON before any reading. |
| `MaxChars` | 8,000,000 | per blueprint | Text size of one transfer. |
| `ChunkChars` | 16,000 | per chunk | Size of one transfer RPC. |
| `PastePerTick` | 4 | per paste, per tick | Roots one paste spawns in a tick. |
| `PasteObjectsPerTick` | 64 | per paste, per tick | Objects (children counted) one paste spawns in a tick; a bigger root still comes in, alone. |
| `ServerPasteObjectsPerTick` | 256 | server, per tick | Objects all pastes spawn together, shared round-robin from a rotating start; the first paste visited always gets one root, so nothing starves. |
| `PrepareObjectsPerTick` | 100 | server, per tick | Objects read (deserialized) for pastes in a tick. The first read of a tick always goes ahead; later pastes wait. Reading measured about 0.55 ms per object. |
| `ReleaseRootsPerTick` | 8 | per paste, per tick | Roots re-sent to clients after a paste switches its constraints on; each root is re-sent once, however many joints it holds. |
| `MaxRunningPastes` | 8 | server | Pastes spawning at once; later ones queue ("queued") and start oldest first. |
| `TransferCharsPerSecond` | 262,144 | per player, each way | Copy downloads are paced by the host; uploads are paced by the tool, and the host refuses faster ones ("too fast"). |
| `ServerTransferCharsPerSecond` | 4,194,304 | server | All copy downloads together, round-robin one chunk per player per turn; it also sets how many players upload at once (rate over per-player rate: 16). |
| `MaxHeldCharsTotal` | 64,000,000 | server | Characters the host keeps for all players' held blueprints and uploads. |
| `CopiesPerSecondTotal` | 8 | server, per second | Copies (whole-contraption serializations) the host makes in any one second. |
| `CopyCooldown` | 0.5 s | per player | Time between copies; a copy also waits for the player's last download. |
| `PasteCooldown` | 1 s | per player | Time between pastes. |
| `UploadCooldown` | 1 s | per player | Time between loads. |
| `MaxPackages` | 100 | per blueprint | Cloud packages one upload makes the host install. |
| `MaxPasteDistance`, `MaxCopyDistance`, `MaxAreaSize`, `MaxScale` | 8192, 8192, 4096, 100 | per action | Reach and size, checked on the JSON before reading. |

Other bounds without a setting: a whole paste is one undo-history update (a bundle holds its roots); bundles
are checked 64 per tick for emptiness; departed players' blueprints, uploads and downloads are freed within a
second; a reference from a paste to the rest of the scene is checked against one snapshot of the scene's ids
taken at most once per tick, shared by every paste read in it; a connected copy indexes the scene's joints once
and stops as soon as it passes `MaxObjects`.

Measured in the editor (200 props, single machine, `Tests/BlueprintCostTests.csx`): area copy 14 ms, shape
check before reading 1.2 ms, reading all 200 for a paste 113 ms, a runner tick spawning them 0.2 ms on average
(1.4 ms at most), a scene-id snapshot of 1,200 objects 4 to 19 ms, then 200 lookups 0.2 ms, joint index 0.04 ms.

## Known limits
Accepted trade-offs, with why:
- **The ghost is drawn on your machine.** It is white where your aim and the blueprint allow a paste, but
  the server checks more (reach of every object, scale, your spawn limits, Building Blocks), so a white ghost
  can still be refused. Checking all of that while aiming would mean asking the server every frame.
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
- **A paste is read in one tick.** The engine resolves references between objects (wires, links, joints)
  only when they are read in one batch, so a paste can't be read a little per tick. A paste bigger than
  `PrepareObjectsPerTick` is read alone in its tick (measured in the editor at about 0.55 ms per object: a 500-prop paste
  stalls one tick for about a quarter second, a 5000-object one for seconds); pastes after it wait for the
  next tick. Splitting the read needs the engine to resolve references across batches. A server wanting
  smaller stalls lowers `MaxTotalObjects` (and `MaxObjects`).
- **A copy is made in one tick.** Serializing a contraption is the engine's Duplicator; it can't be spread
  over ticks. `CopiesPerSecondTotal` and `MaxObjects` bound how often and how big. An area copy looks at
  every root object in the scene (cheap checks first) rather than a physics query, which would miss objects
  without colliders; a connected copy indexes every joint in the scene once.
- **Queued pastes report later.** A paste that waits in line is read after its tool action is posted, so the
  post-action lists no created objects for it, and a refusal found when it is read (blocked object, spawn
  rule) arrives as a notice instead of the tool's answer.
- **Scene references use a snapshot.** Scripts can't look an id up in the scene's directory, so references
  from a paste to objects outside it are checked against the scene's ids gathered once per tick (only when a
  paste refers outside itself; model and material ids are skipped). An object made later in the same tick
  is missed, but no blueprint can hold its id yet.
- **The memory cap counts characters.** `MaxHeldCharsTotal` sums blueprint text; the parsed form the host
  also keeps costs several times more, so the real memory is a multiple of the cap.
- **Re-sending after a paste only matters online.** The constraint release re-sends each networked root
  once, spread over ticks; in a single-player game nothing is sent.
- **Circuit and Chip round trips are tested with a stand-in.** Addons must not depend on each other, so the
  automated test uses a component shaped like a wired Chip; the real contraption is checked by hand (below).

## Not automated
These need real mouse and keyboard in a running game; check them by hand after changes:
- Toolgun inputs: secondary copies (aimed and area), primary pastes, reload clears; hints read Paste / Copy / Copy area / Clear, and Pasting during a paste.
- The ghost follows the aim and turns with the view, white when valid and red when not; *Paste at original position* shows it at the copy spot.
- The area box draws in the accent colour at the aim point and resizes with *Area size*.
- The crosshair turns red on someone else's object (connected copy) with prop protection on.
- The settings rows render under the browser, in order (Copy an area, Area size, Area takes connected, then Paste frozen, Paste at original position, Keep constraints), and changing one changes the tool (the automated test checks the rows' order and that the Copy an area switch changes the tool; this checks how they look and that the slider works).
- The status line shows the held object count, *n%* during a download, and *n/m* during a paste; the notice appears when the paste ends.
- The browser sheet: its labels read as English words (the automated test sees them only as phrase keys, since the harness has no Blueprint phrases), its notices (saved, refused, copied) read as English, every button, folder navigation, selection border and check (selecting never moves anything), the name field, Copy text (clipboard) and Import (pasting text into the field), and its look in the tool menu at 16:9, 4:3 and 21:9.
- Undo from the undo menu or key removes a whole paste in one step, also mid-paste (automated through `Player.RunUndo`, by hand through the real input).
- A second client: copy and paste as a non-host (download and upload over the network), the upload limit refusal as a client, refusing someone else's prop with prop protection on.
- A 200-prop contraption with Circuit wires and a Chip: save, restart the map, load and paste queued. (The automated round trip uses a stand-in component with a wire list and long source, since addons must not depend on each other.)
- A client who disconnects mid-paste: the rest of the paste stops and what came in is removed.
- Several players pasting and copying big contraptions at once on a real server: pastes queue with the notice and start on their own, downloads arrive at a steady pace (*n%*), and nobody's frame rate stalls beyond the one-tick read of a paste.
- Loading a file as a client when the server refuses it (for example over the object limit): no ghost or Paste hint appears.
- A contraption of curved building blocks: the paste waits for the block models, then comes in without a stall; with Building Blocks off for you, the paste is refused.
