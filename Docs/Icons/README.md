# Addon covers

1024x1024 DEV and Release covers, one folder per addon; the Extender's are its three thumbnails. `Review.png` shows all ten, DEV above Release. Nothing is uploaded.
Rebuild with `powershell -NoProfile -ExecutionPolicy Bypass -File Docs/Icons/compose.ps1` (add a name for one addon), then `workshop/CollectionCovers.ps1` for the two collection covers.

- **One signature:** near-black ground lit in the addon's one colour with faint rays, a glow and shadow behind the object, a thin frame with two cut corners, a stepped name plate, and the three-block mark with "BUILDKIT / BY ZSG STUDIOS". DEV and Release differ only in the tag and the bottom stripe. It is all drawn by `Cover` in `Covers.cs`.
- **One light:** every picture is a render with the camera, hard light, edge lights and crate of `cover_scene.py`. Anything made with `lit(...)` (lamp, screens, wire, ghost outlines) also goes into `source/<name>_glow.png`, which `Covers.cs` blooms.
- **Colours:** Extender steel white, Circuit green, Access cyan, Blueprint blue, Stack orange, Align violet, Surface lime, Sign pink, Safeguard red, Kestrel gold.
- **Readable small:** two or three large objects. `Review.png` ends with all ten at 128 pixels.
- **Sources:** `source/<name>.png` comes from `<name>_render.py`. Each script's first lines say how to run it.
- **Safeguard:** a thrown crate smashes on a shield-shaped barrier and the player behind it is safe: crate, shield, player, one impact point.

## Kestrel

- **Art:** `source/kestrel.png` is a Blender render of the current turret meshes (built-in base nameplate, blank as without Circuit) holding the M4A1 from the engine's base content, posed with the numbers in `KestrelTurret`/`KestrelGrip`. It is not an in-game screenshot.
- **Re-render** after a model change, then run `compose.ps1`:
  `blender -b --factory-startup -P Docs/Icons/kestrel_render.py -- <circuit_turret>/Assets/turret/models <engine>/game/addons/content/Assets/weapons/m4a1 <full path>/Docs/Icons/source/kestrel.png 160`
- **Words:** name and line are the live cover's ("KESTREL", "TURN GUNS INTO TURRETS"). The turret takes USP, Colt 1911, revolver, MP5, M4A1, sniper rifle, shotgun and RPG, so the line must not say "any gun".
- **Changed from the live cover:** BUILDKIT badge in place of "TURRET MOUNT", and a gold background (rust before), unused by the other addons.
- **Menu icons:** nothing new needed. Circuit's parts list shows the turret with a Material glyph (`track_changes`) like every other part, and Sandbox renders the entity's tile from its prefab.

Not verified: no user sign-off; the Sign screen and chrome material are illustrations, not renders of what the addons show in game; the menu icons were read from code, not looked at in game.

## Circuit

- **Art:** `source/circuit.png` is a Blender render of the current Button and lit Lamp (Industrial) joined by a wire, dressed by the code in `tools/Circuit/PartSheets.py`. Not an in-game shot. Name and line are the live cover's.
- **Re-render** after a model change: `blender -b --factory-startup -P Docs/Icons/circuit_render.py -- <repo> <repo>/Docs/Icons/source`, then `compose.ps1`.

## Access

- **Art:** `source/access.png` is a Blender render of the current Hackpad mesh in front of Circuit's smart lock with its handle and name tag. Not an in-game shot. Name and line are the live cover's.
- **Re-render** after a model change: `blender -b --factory-startup -P Docs/Icons/access_render.py -- <repo> <repo>/Docs/Icons/source`, then `compose.ps1`.

## Sandbox Extender

`Extender/` holds the game package pictures with the RELEASE badge, `Extender/DEV/` the three thumbnails with the DEV badge; `Extender/Review.png` shows all of them. Names and sizes follow Sandbox's own `presentation/` folder (the public docs state no sizes):

| File | Size | Goes to `extender/presentation/` as |
|---|---|---|
| `thumb-square.png` | 1024x1024 | `thumb-square.png` |
| `thumb-wide.png` | 910x512 | `thumb-wide.png` |
| `thumb-tall.png` | 510x910 | `thumb-tall.png` |
| `loading.jpg` | 3840x2160 | `screenshots/loading.jpg` |

- **Loading screen:** the menu's `LoadingOverlay` shows the package's loading media if one is set on its web page, otherwise the first screenshot, and draws the icon, title, organisation, vignette and progress itself. So the picture is only a scene and the name, like Sandbox's hero screenshot: no badge or line, the same file for both.
- **Art:** Blender renders (`extender_render.py`) of the Kestrel turret, the M4A1 and Circuit parts, dressed as the game shows them (key caps, legends, readout, name tags, button cap, camera lens), and a plain ground and sky. Not in-game shots. No Facepunch or s&box logo or lettering.
- **Re-render:** `blender -b --factory-startup -P Docs/Icons/extender_render.py -- <turret models> <m4a1 folder> <full path>/source/extender.png 160 <circuit/Assets/circuit/field> parts`, and again with `source/extender_loading.png` and `scene`.

## Where the parts come from

Nothing in these pictures is taken from Sandbox's files. The frame, badges and words are drawn by `Covers.cs` with Windows fonts (Impact, Arial Black, Segoe UI Black).

| Picture | Parts |
|---|---|
| Sign, Surface, Blueprint, Stack, Align | Ours, modelled in Blender, with the shared crate |
| Circuit, Access | Our Circuit and Access meshes |
| Safeguard | Ours, modelled in Blender: the player figure, the shield, the impact and the shared crate |
| Kestrel | Turret meshes and textures: ours. M4A1 model and textures: the engine's base content (`addons/content/Assets/weapons/m4a1`) |
| Extender | Turret and Circuit parts: ours. M4A1: the engine's base content. Sky and grass of the loading picture: ours |
