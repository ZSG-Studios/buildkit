# Buildkit | Surface

**Needs the [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806). It does not load in normal Sandbox.**

[Workshop release](https://steamcommunity.com/sharedfiles/filedetails/?id=3862537151) · [Workshop DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3862525154) · [Release collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535585) · [DEV collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535472) · [API guide](Docs/Architecture.md) · [Changes](CHANGELOG.md)

Subscribe to the Sandbox Extender and this addon, then start the Sandbox Extender instead of Sandbox.

Playing with friends? Use the same edition on the host and clients, and disable the DEV version of this addon before
enabling Release.

A Sandbox toolgun tool (Tools → Render → Surface) that changes how a prop's material looks.
Sandbox's Material tool swaps the material and its Colour tool tints the prop; Surface edits the
material itself: tint, texture, gloss, metal, normals, glow and transparency.

Part of [Buildkit](../README.md). Idea credit: material-editor-tool for Garry's Mod by CFC Servers. None of its code is used.

## Using it

| Input | Does |
|---|---|
| Primary | Apply the settings to the aimed prop |
| Secondary | Eyedropper: pick up the material and colour of a prop or a map face |
| Reload | Put the original look back |

With **Preview on aimed prop** on, the prop under the crosshair wears the settings until you look
away or apply them. Each apply or restore is one undo.

## Settings

| Setting | Notes |
|---|---|
| Slot | -1 changes every slot. Slots that share one material share its settings. |
| Material | Sandbox's material picker, which lists Workshop materials; the eyedropper also picks up the game's own. Empty keeps the prop's own. The host refuses a material it can't load. |
| Tint, Brightness | Multiply the colour texture. Some shaders, such as the citizen's eyes, ignore it. |
| Opacity | Below 1 makes the material see-through. |
| Texture scale, offset, scroll | Main texture coordinates. There is no rotation: the shader has none. |
| Gloss | The shader's roughness control. 1 is unchanged, higher is glossier, 0 is matte. |
| Set metalness, Metalness | Replaces the material's metalness. |
| Normals | 0 is flat, 1 is unchanged. Only shows on materials with real bumps, not on see-through ones. |
| Glow strength and colour | Self-illumination. |
| Footsteps | Changes the prop's footstep surface. |

**Reset settings** clears the panel. Save named presets with Sandbox's tool presets; they are kept on
your computer.

You can change props you are allowed to use, never players or the map. Picking changes nothing on
the source. Terrain and compiled-map geometry do not give their material to scripts.

## Server rules

The host's `SurfacePolicy` sets the number of changed props per player (200), requests per second
(10), whether materials and surfaces may be changed, and the widest values accepted. Each player keeps
up to 128 changes to undo. A host game can veto a change with `SurfaceBuildGuard.Use( rule )`, or switch
the tool off with `SurfaceGameItems`.
