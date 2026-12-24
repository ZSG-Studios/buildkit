# Sandbox Extender changelog

## First release, 24 December 2026

First version. Lines marked "seen in the editor" were seen on 23 December 2026 by one player, and the code has changed since. The rest has not been checked in game.

### For players

- Facepunch's Sandbox with extra code that addons can call, built from the development version of 24 December 2026. The start, spawn menu and HUD are Sandbox's own. (seen in the editor)
- Models, textures and sounds come from the Sandbox installed with s&box; the package holds none of Sandbox's assets. Its animation graphs can't be read that way, so weapons and players move by the Extender's own. (seen in the editor, one player)
- Every seated player can drive a linked build, as in that version; on Steam's Sandbox only the first one seated does.
- A rope, elastic or slider with a wall or model material is drawn with that material's picture; in Sandbox it is invisible. One that can't be drawn looks like plain rope. The rope tool's material pictures sit in their places.
- Only addons made for Sandbox Extender load. Dupes, saves, spawnlists and tool presets made in normal Sandbox stay with normal Sandbox.
- The Workshop tabs list dupes and saves published from Sandbox Extender beside Sandbox's.
- Web pages, video and streamed audio from addons, with your own off switch: `extender_media 0`. It does not stop a page or video an addon opens without asking the Extender first.
- Addons can turn speech into words only after you type `extender_voice_listen 1`. It then stays on, on every server, until you type `extender_voice_listen 0`.
- Addons can speak text with your computer's own voices. `extender_speech_volume 0` mutes it. (the call was seen to succeed; not heard)
- Addons can read your saved creations and the names of the people in your party without asking.
- A game started with a chosen map opens that map.
- The loading screen shows the picture of the Sandbox installed with s&box, for the host and for players who join. Until the game's own code runs, s&box shows its own. (seen on the development engine, not on Steam)
- What addons can call is listed in [API.md](API.md).
- The scoreboard does not show who you muted in text chat, because Steam's engine cannot tell it yet.

### For addon makers

- A server rule can refuse a player starting to drive a prop (`sandbox.drive.start`). A `SpawnFilter` rule for `dupe` is told the route the host saw: a stored dupe's id, `unknown` for a Duplicator tool paste, nothing for a paste by other host code such as Blueprint. It is the route, not proof of where the file came from; whether `unknown` is allowed is your choice. Not checked in game.
- Events for things scripts cannot see, and your own events between addons. (seen in the editor)
- Rules that refuse an action with a reason: spawning, tools, joining, chat commands, removing, the physgun, wiring, copying, undo, cleanup and the inspector. (an early version was seen in the editor)
- `ObjectAccess` lets a player use an object they do not own, per right.
- `SpawnFilter` hides and refuses spawn menu entries per player. `MenuPages` adds pages that leave with your addon.
- `HostLobby` changes the lobby's name, size and privacy; it never opens the lobby further than the host chose.
- Notices, `!name` chat commands, HUD cards, and console commands and settings of your own. (notices seen in the editor)
- Saved data, server records, opt-in web requests, stats and leaderboards. (scores seen in the editor)
- Sound from code, streamed audio, addon-owned mixers, models from triangles, clothing, curves and noise, splines and pictures of models. (sound, models and curves from code seen in the editor)
- Background jobs that spread work over frames.
- `ScriptDamageable` passes damage to your component.
- Saved and Workshop creations, the server browser and party (read only), languages, performance numbers, stream chat events and VR controllers.
- If one addon's menu tab cannot be made, the other tabs stay.

### For games that compile it in

- `HostGame.Api` registers the game's own rules, grants and events, and `HostOptions` switches parts off.
- `HostOptions.OneDriverPerContraption` gives driving as on Steam's Sandbox.
- A game can draw the voice permission prompt itself and set addons' keys.
- `Update-Sandbox.ps1 -Target` builds the patched Sandbox into an empty folder. `New-SandboxSnapshot.ps1` fetches the locked Sandbox from Facepunch and checks it.
- `tools/Check-Lock.ps1` says when the locked Sandbox is out of date.
