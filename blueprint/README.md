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
The server sets them (`BlueprintPolicy`): 500 objects and 8 million characters of text per blueprint, 4 objects per tick,
a 1 second wait between pastes, half a second between copies and a second between loads, at most 100
downloadable packages per blueprint, pastes within 8192 units of you (every pasted object, also at the
original position) and area copies centred within 8192 units, at most 5000 objects counting every child,
and no pasted object scaled more than 100 times. You run one paste at a time; a server may also cap how many
pastes run at once for everyone ("Too many pastes are running, try again soon"). A paste stops and is removed
if you leave before it finishes.
A loaded blueprint becomes yours (ghost and Paste hint) only once the server accepts it; if you load two
quickly, you end up holding whichever the server accepted last. Objects the Duplicator never copies
(map geometry, players, cameras, sky, post-processing, action graphs, ...) are skipped when copying and refused when pasting.
Building blocks paste only for players who may build (Sandbox's Building Blocks setting), and their models
are built before the paste starts, like the Duplicator's.

## Known limits
Accepted trade-offs, with why:
- **The ghost is drawn on your machine.** It is white where your aim and the blueprint allow a paste, but
  the server checks more (reach of every object, scale, your spawn limits, Building Blocks), so a white ghost
  can still be refused. Checking all of that while aiming would mean asking the server every frame.
- **Uploads go out all at once.** Loading a file sends every chunk (16k characters each, up to 8 million characters) in one go,
  and the server checks each chunk's size and order as it arrives. A big blueprint is a burst of traffic;
  the one second wait between loads keeps it from repeating.
- **Copy reach.** The 8192-unit copy limit bounds only the centre of an area box (the box reaches half its
  size past it), and *Area takes connected* follows links to objects at any distance, as a connected copy
  does. Everything copied still has to be yours. A server wanting a hard copy radius lowers the area size.
- **Blocked components are found after reading.** Sandbox's Duplicator checks the JSON for blocked type names;
  scripts can't read type names, so Blueprint reads the objects switched off with scripts disabled and checks
  their components. Blocked components' property setters still run during that read. Game-specific action
  graph classes that don't derive from Sandbox's `SimpleActionComponent` are not caught.
- **One undo-history update per pasted object.** Sandbox's undo sends you its history each time an object
  joins an entry, and tools add one object at a time, so a 500-object paste sends 500 small updates. Fixing it
  needs Sandbox to add objects in bulk.
- **The status line is numbers only** (*40*, *50%*, *12/40*): Sandbox shows status text as it is, and scripts
  can't translate words. The Paste hint reads *Pasting* during a paste.
- **Loading and Reload aren't tool actions.** Sending a blueprint to the server or dropping it changes nothing in the
  world, so a host game's tool-action rules see copies and pastes but not loads or Reload.
- **Loading twice within a second drops both.** A load refused for the one second wait also drops the upload
  already coming in, so loading two files within a second leaves you holding neither ("Slow down a little").
  Keeping the first would mean the host tracks two uploads per player at once; loading again after a second works.
- **No server-wide paste cap by default.** Each player runs one paste at a time; `BlueprintPolicy.MaxRunningPastes`
  caps everyone together but is off (0) in Sandbox, which keeps its defaults permissive.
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
- Loading a file as a client when the server refuses it (for example over the object limit): no ghost or Paste hint appears.
- A contraption of curved building blocks: the paste waits for the block models, then comes in without a stall; with Building Blocks off for you, the paste is refused.
