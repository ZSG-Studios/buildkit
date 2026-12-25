# Buildkit | Blueprint: Workshop page

## Change notes (release)

```text
Runs in normal Sandbox again and needs nothing else. The Sandbox Extender is dropped.
Removed: changing limits from the console.
Blueprints saved in the Extender don't show up in Sandbox; the page says how to copy them over.
- Fixed an error when copying a single target.
- Where a protection addon such as Buildkit | Safeguard guards a build, a copy leaves out what belongs to others.
- Game makers: check permissions with `BlueprintBuildGuard.Use( rule )`.
```

## Change notes (DEV)

```text
Development build. Runs in normal Sandbox again and needs nothing else. The Sandbox Extender is dropped.
Removed: changing limits from the console.
Blueprints saved in the Extender don't show up in Sandbox; the page says how to copy them over.
- Fixed an error when copying a single target.
- Where a protection addon such as Buildkit | Safeguard guards a build, a copy leaves out what belongs to others.
- Game makers: check permissions with `BlueprintBuildGuard.Use( rule )`.
```

## Page description (release)

```text
[b]Runs in normal s&box Sandbox. It needs nothing else.[/b]
Used it in the Sandbox Extender? Blueprints saved there don't show up in Sandbox, because each game keeps its own files. To bring them over, copy the files in s&box's [b]data/zsg/sandbox_extender/blueprint[/b] folder into [b]data/facepunch/sandbox/blueprint[/b], without replacing files of the same name. Blueprints you saved in Sandbox before are still there.

[b]Blueprint • Release[/b]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3860467821]Try Blueprint DEV[/url]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3862535585]Whole Buildkit collection[/url]

Save a workbench, a vehicle or a wired control panel and use it again on another map. Blueprint copies the parts you can edit, including compatible wires and chips, and shows where the build will land.

[h2]Choose what to copy[/h2]
[list]
[*]Open [b]Q → Tools → Building → Blueprint[/b]. Right-click one leg of a welded workbench to copy the whole bench.
[*]For loose pieces, turn on [b]Copy an area[/b] and adjust the blue box. Enable [b]Include linked props[/b] to pick up connected parts outside it.
[/list]

[h2]Build a library and share it[/h2]
[list]
[*]Enter a folder name and choose [b]New folder[/b]. Give your copy a name and press [b]Save[/b]. Scroll through your library and select a build to [b]Load[/b].
[*]Use [b]Copy text[/b] to share a saved build. To bring in a Sandbox Duplicator file, put it in [b]data/blueprint/[/b], open the destination folder and choose [b]Import .dup[/b].
[/list]

[h2]Place a copy[/h2]
[list]
[*]Turn to rotate the preview. Aim at a clear surface and left-click when the preview turns white.
[*]Leave [b]Paste frozen[/b] on while you line up moving parts. Enable [b]Keep constraints[/b] to preserve welds and ropes.
[*]One undo removes the entire paste, even during placement. Press Reload to clear the preview without deleting your save.
[/list]

On a shared server, make sure the addons your build uses are installed. Large pastes can pause while the server is busy.

Blueprints with Circuit parts saved before 21 December 2026 can't be pasted. Copy the build again and save it.

Circuit's Microphone, Voice Command gate and Voice Speaker are gone. A blueprint holding one pastes without that part and its wires.

[b]Playing with friends?[/b] Use the same edition on the host and clients. Disable the DEV version of this addon before enabling Release.

[b]Testers wanted[/b]
Keep a backup of builds you care about. Try moving a save between folders and pasting it on a fresh map. Tell us the prop count and which connections or constraints went missing.

[b]Found a bug?[/b]
[url=https://github.com/ZSG-Studios/buildkit/issues/new?labels=bug%2CBlueprint&title=%5BBlueprint%5D%20%5BRelease%5D%20&body=Blueprint%20%E2%80%A2%20Release%20%E2%80%A2%20Workshop%203858906846%0Ahttps%3A%2F%2Fsteamcommunity.com%2Fsharedfiles%2Ffiledetails%2F%3Fid%3D3858906846%0A%0AWorkshop%20build%20and%20map%0A%0ASolo%2C%20host%20or%20guest%0A%0ASteps%20to%20reproduce%0A1.%20%0A%0AExpected%20result%0A%0AActual%20result%0A%0AScreenshot%20or%20exact%20error%20text%20%28remove%20private%20information%29%0A]Report a bug on GitHub — Blueprint (Release)[/url]. We’ll resolve all reported issues within 24–48 hours of receiving your report.

Include your build, map, whether you played solo or as host or guest, steps to reproduce, and the expected and actual results. Attach a screenshot or the exact error if possible. Remove private information before posting.

[i]Buildkit by ZSG Studios • s&box Sandbox[/i]
```

## Page description (DEV)

```text
[b]This is a development build.[/b]
[b]Runs in normal s&box Sandbox. It needs nothing else.[/b]
Used it in the Sandbox Extender? Blueprints saved there don't show up in Sandbox, because each game keeps its own files. To bring them over, copy the files in s&box's [b]data/zsg/sandbox_extender_dev/blueprint[/b] folder into [b]data/facepunch/sandbox/blueprint[/b], without replacing files of the same name. Blueprints you saved in Sandbox before are still there.

[b]Blueprint • DEV[/b]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3858906846]Get the release version[/url]  |  [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3862535472]Whole Buildkit DEV collection[/url]

Save a workbench, a vehicle or a wired control panel and use it again on another map. Blueprint copies the parts you can edit, including compatible wires and chips, and shows where the build will land.

[h2]Choose what to copy[/h2]
[list]
[*]Open [b]Q → Tools → Building → Blueprint[/b]. Right-click one leg of a welded workbench to copy the whole bench.
[*]For loose pieces, turn on [b]Copy an area[/b] and adjust the blue box. Enable [b]Include linked props[/b] to pick up connected parts outside it.
[/list]

[h2]Build a library and share it[/h2]
[list]
[*]Enter a folder name and choose [b]New folder[/b]. Give your copy a name and press [b]Save[/b]. Scroll through your library and select a build to [b]Load[/b].
[*]Use [b]Copy text[/b] to share a saved build. To bring in a Sandbox Duplicator file, put it in [b]data/blueprint/[/b], open the destination folder and choose [b]Import .dup[/b].
[/list]

[h2]Place a copy[/h2]
[list]
[*]Turn to rotate the preview. Aim at a clear surface and left-click when the preview turns white.
[*]Leave [b]Paste frozen[/b] on while you line up moving parts. Enable [b]Keep constraints[/b] to preserve welds and ropes.
[*]One undo removes the entire paste, even during placement. Press Reload to clear the preview without deleting your save.
[/list]

On a shared server, make sure the addons your build uses are installed. Large pastes can pause while the server is busy.

Blueprints with Circuit parts saved before 21 December 2026 can't be pasted. Copy the build again and save it.

Circuit's Microphone, Voice Command gate and Voice Speaker are gone. A blueprint holding one pastes without that part and its wires.

[b]Playing with friends?[/b] Use the same edition on the host and clients. Disable the DEV version of this addon before enabling Release.

[b]Testers wanted[/b]
Keep a backup of builds you care about. Try moving a save between folders and pasting it on a fresh map. Tell us the prop count and which connections or constraints went missing.

[b]Found a bug?[/b]
[url=https://github.com/ZSG-Studios/buildkit/issues/new?labels=bug%2CBlueprint&title=%5BBlueprint%5D%20%5BDEV%5D%20&body=Blueprint%20%E2%80%A2%20DEV%20%E2%80%A2%20Workshop%203860467821%0Ahttps%3A%2F%2Fsteamcommunity.com%2Fsharedfiles%2Ffiledetails%2F%3Fid%3D3860467821%0A%0AWorkshop%20build%20and%20map%0A%0ASolo%2C%20host%20or%20guest%0A%0ASteps%20to%20reproduce%0A1.%20%0A%0AExpected%20result%0A%0AActual%20result%0A%0AScreenshot%20or%20exact%20error%20text%20%28remove%20private%20information%29%0A]Report a bug on GitHub — Blueprint (DEV)[/url]. We’ll resolve all reported issues within 24–48 hours of receiving your report.

Include your build, map, whether you played solo or as host or guest, steps to reproduce, and the expected and actual results. Attach a screenshot or the exact error if possible. Remove private information before posting.

[i]Buildkit by ZSG Studios • s&box Sandbox[/i]
```
