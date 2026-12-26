# Buildkit | Surface: Workshop page

## Listing

| | DEV | Release |
|---|---|---|
| Title | `[DEV] Buildkit | Surface` | `Buildkit | Surface` |
| Summary | Change how a prop's material looks without swapping the prop. | the same |
| Tags | set by the publisher (addon, and the game it needs) | the same |
| Icon | `Docs/Icons/Surface/DEV.png` | `Docs/Icons/Surface/Release.png` |
| Item | new, Public | new, Public |

Pictures, in `Exports/Workshop/new`: `surface_eyedropper.png`. `surface_before.png` and `surface_after.png` are **not usable** (both show the same white cube): retake them.

## Change notes (release)

```text
- The eyedropper picks up the terrain layer under the crosshair.
- On the walls and floors of most maps it now tells you that the game does not let tools read them.
```

## Change notes (DEV)

```text
Development build.
- The eyedropper picks up the terrain layer under the crosshair.
- On the walls and floors of most maps it now tells you that the game does not let tools read them.
```

## Page description (release)

```text
[b]Runs in normal Sandbox. Needs nothing else.[/b]

[b]Surface • Release[/b]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3862525154]Try Surface DEV[/url]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3862535585]Whole Buildkit collection[/url]

Change how a prop's material looks without swapping the prop.

[h2]Edit a look[/h2]
[list]
[*]Open [b]Q → Tools → Render → Surface[/b].
[*]Material, tint, brightness and opacity. The material picker lists Workshop materials.
[*]Texture scale, offset and scroll.
[*]Gloss, metalness, normal strength and glow.
[*]Footstep surface.
[*]One material slot or all of them.
[/list]

Glow and texture scale work on most materials. Blend materials take only texture scale and masked tint, and the tool says so. Making a detailed material glow turns its fine detail off. There is no texture rotation.

[h2]Apply, pick and restore[/h2]
[list]
[*][b]Primary[/b] applies your settings. With the preview on, the prop you aim at shows them first.
[*][b]Secondary[/b] is an eyedropper: pick up the look of a prop, a model placed in the map or the terrain. The walls, floors and ceilings of most maps can't be picked up, and the tool tells you so.
[*][b]Reload[/b] restores the original. Each apply or restore is one undo.
[*]Save your settings as named presets with Sandbox's tool presets.
[/list]

You can change props you are allowed to use, never players or the map. A game can limit changes or turn the tool off with its own script.

Idea credit: material-editor-tool for Garry's Mod by CFC Servers. None of its code is used.

[b]Playing with friends?[/b] Use the same edition on the host and clients. Disable the DEV version of this addon before enabling Release.

[b]Testers wanted[/b]
Apply a look to one material slot, then to all of them, and press Reload. If a prop does not get its original look back, tell us the prop, the material and the settings you used.

[b]Found a bug?[/b]
[url=https://github.com/ZSG-Studios/buildkit/issues/new?labels=bug%2CSurface&title=%5BSurface%5D%20%5BRelease%5D%20&body=Surface%20%E2%80%A2%20Release%20%E2%80%A2%20Workshop%203862537151%0Ahttps%3A%2F%2Fsteamcommunity.com%2Fsharedfiles%2Ffiledetails%2F%3Fid%3D3862537151%0A%0AWorkshop%20build%20and%20map%0A%0ASolo%2C%20host%20or%20guest%0A%0ASteps%20to%20reproduce%0A1.%20%0A%0AExpected%20result%0A%0AActual%20result%0A%0AScreenshot%20or%20exact%20error%20text%20%28remove%20private%20information%29%0A]Report a bug on GitHub — Surface (Release)[/url]. We’ll resolve all reported issues within 24–48 hours of receiving your report.

Include your build, map, whether you played solo or as host or guest, steps to reproduce, and the expected and actual results. Attach a screenshot or the exact error if possible. Remove private information before posting.

[i]Buildkit by ZSG Studios • s&box Sandbox[/i]
```

## Page description (DEV)

```text
[b]This is a development build.[/b]
[b]Runs in normal Sandbox. Needs nothing else.[/b]

[b]Surface • DEV[/b]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3862537151]Get the release version[/url]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3862535472]Whole Buildkit DEV collection[/url]

Change how a prop's material looks without swapping the prop.

[h2]Edit a look[/h2]
[list]
[*]Open [b]Q → Tools → Render → Surface[/b].
[*]Material, tint, brightness and opacity. The material picker lists Workshop materials.
[*]Texture scale, offset and scroll.
[*]Gloss, metalness, normal strength and glow.
[*]Footstep surface.
[*]One material slot or all of them.
[/list]

Glow and texture scale work on most materials. Blend materials take only texture scale and masked tint, and the tool says so. Making a detailed material glow turns its fine detail off. There is no texture rotation.

[h2]Apply, pick and restore[/h2]
[list]
[*][b]Primary[/b] applies your settings. With the preview on, the prop you aim at shows them first.
[*][b]Secondary[/b] is an eyedropper: pick up the look of a prop, a model placed in the map or the terrain. The walls, floors and ceilings of most maps can't be picked up, and the tool tells you so.
[*][b]Reload[/b] restores the original. Each apply or restore is one undo.
[*]Save your settings as named presets with Sandbox's tool presets.
[/list]

You can change props you are allowed to use, never players or the map. A game can limit changes or turn the tool off with its own script.

Idea credit: material-editor-tool for Garry's Mod by CFC Servers. None of its code is used.

[b]Playing with friends?[/b] Use the same edition on the host and clients. Disable the DEV version of this addon before enabling Release.

[b]Testers wanted[/b]
Apply a look to one material slot, then to all of them, and press Reload. If a prop does not get its original look back, tell us the prop, the material and the settings you used.

[b]Found a bug?[/b]
[url=https://github.com/ZSG-Studios/buildkit/issues/new?labels=bug%2CSurface&title=%5BSurface%5D%20%5BDEV%5D%20&body=Surface%20%E2%80%A2%20DEV%20%E2%80%A2%20Workshop%203862525154%0Ahttps%3A%2F%2Fsteamcommunity.com%2Fsharedfiles%2Ffiledetails%2F%3Fid%3D3862525154%0A%0AWorkshop%20build%20and%20map%0A%0ASolo%2C%20host%20or%20guest%0A%0ASteps%20to%20reproduce%0A1.%20%0A%0AExpected%20result%0A%0AActual%20result%0A%0AScreenshot%20or%20exact%20error%20text%20%28remove%20private%20information%29%0A]Report a bug on GitHub — Surface (DEV)[/url]. We’ll resolve all reported issues within 24–48 hours of receiving your report.

Include your build, map, whether you played solo or as host or guest, steps to reproduce, and the expected and actual results. Attach a screenshot or the exact error if possible. Remove private information before posting.

[i]Buildkit by ZSG Studios • s&box Sandbox[/i]
```
