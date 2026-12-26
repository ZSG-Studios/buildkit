# Surface architecture

## How it works

1. The tool (`SurfaceTool`, shared) sends the panel's settings to the host over an owner-only RPC.
2. The host (`SurfaceServerHost`) checks the request, clamps it, and writes a text form of the
   prop's whole look into `SurfaceState.Look`, a `[Property]` that is also synced from the host.
3. Every machine renders that text for itself (`SurfaceApplier`): it takes shared material copies
   from `SurfaceCache` and sets them on the renderers' scene objects. Scene objects are never saved
   or networked, so duplicates and snapshots hold only the text.

A prop with one material gets a whole-object override. On a model with several, each slot's own
model material is marked with the `surface_slot` attribute and overridden by that mark, because
scripts cannot reach `ModelRenderer.Materials`. Slots sharing a material share its settings.

The preview (`SurfaceAim`) uses the same applier on the aimed prop, on this machine only.

## Public API

| Name | Side | Signature | Example |
|---|---|---|---|
| Limits | host | `SurfacePolicy SurfaceServerHost.Policy()` | `SurfaceServerHost.Policy().MaxEditedPerPlayer = 50;` |
| Apply | host | `SurfaceRefusal SurfaceServerHost.Apply( SurfaceRequest request )` | returns null, or a reason code |
| Restore | host | `SurfaceRefusal SurfaceServerHost.Reset( SurfaceRequest request )` | returns null, or a reason code |
| Set a look directly (no checks, no undo) | host | `void SurfaceServerHost.Write( GameObject root, string look )` | `SurfaceServerHost.Write( prop, "" );` |
| Read a look | host | `string SurfaceServerHost.Look( GameObject root )` | |
| Props a player changed | host | `int SurfaceServerHost.Edited( Connection owner )` | |
| Veto | host | `SurfaceBuildGuard.Use( SurfaceBuildRule rule )` (`Install( func )` is the older form and still works) | a host game's rule |
| Item restriction | all | `SurfaceGameItems.Exclude( new[] { "surface" } )` | install on host and clients |
| Target test | all | `GameObject SurfaceTargets.Root( GameObject hit )` | null for the map, players, plain objects |
| Build a look | all | `SurfaceDocument.Set( int slot, SurfaceSettings settings )`, `Write()`, `Read( text )` | slot -1 is every slot |
| What is shown | all | `Material SurfaceState.Shown( ModelRenderer renderer, int slot )` | |

## Look text

JSON, `""` for none. Values at their neutral setting are left out.

```json
{"all":{"tint":"1,0,0","scale":"2,2"},"slots":{"1":{"glow":"2","glow_color":"0,1,0"}},"surface":"surfaces/metal.surface","was":""}
```

Stable once released: these keys, `SurfaceState.Look` and the class names.

## Shader parameters

| Setting | Parameter | Feature |
|---|---|---|
| Tint, brightness | `g_vColorTint`; blend: `g_flTintColorA` to `D` (masked parts only) | |
| Scale, offset, scroll | `g_vTexCoordScale`, `g_vTexCoordOffset`, `g_vTexCoordScrollSpeed`; blend scale: `g_vTexCoordScaleA`, `2` to `4` | |
| Gloss | `g_flRoughnessScaleFactor` (an exponent) | |
| Metalness | `g_flMetalness` | `F_METALNESS_TEXTURE` = 0 |
| Normal strength | `g_flNormalMapScaleFactor` | `F_SCALE_NORMAL_MAP` |
| Glow | `g_vSelfIllumTint`, `g_flSelfIllumBrightness`, `g_tSelfIllumMask`, `g_flSelfIllumAlbedoFactor` | `F_SELF_ILLUM`, and `F_DETAIL_TEXTURE` = 0 |
| Opacity | `g_flOpacityScale` | `F_TRANSLUCENT` |

They are written before the copy is first drawn: a drawn copy does not pick up later values.

## Checked on screen (2026-12-23, solo listen host)

Before and after captures in Play: material swap, tint, brightness, opacity, scale, offset, scroll,
gloss, metalness, normals, glow, one slot of two (both ways), every slot, the settings panel and an
apply through the toolgun mode, including the footstep surface on the collider. Normals at 0 only
show on a material with real bumps (`metal_trim_01`), not on a fine tile. The citizen's eye shader
ignores tint.

## Open items

- No rotation of the main texture: the shader has no parameter for it.
- Materials on `generic.shader` take only tint.
- Blend materials (`blendable.shader`) take only scale and masked tint; the tool says so when asked for more.
- Glow turns a material's detail texture off: with it on, nothing glows (seen on the wooden chair).
- A copy that arrives with an owner counts toward `MaxEditedPerPlayer`; over the limit it arrives without its look.
- While the listen host is previewing, a full refresh of that prop from another tool can't carry the
  preview: the preview lives only on the host's scene objects.
- The eyedropper reads map faces from `MeshComponent`, and terrain from
  `Terrain.GetMaterialAtWorldPosition`; a terrain layer is pasted as a copy of `materials/default.vmat`
  with the layer's colour and normal pictures. Compiled-map geometry is not read: `SceneWorld.Trace` and
  its result's `Material` are refused to scripts (Check-Steam, Steam 26.12.18 and master).
- Seen in Play since (solo): the eyedropper on a prop and a map face, tool presets, and a Facepunch
  cloud material applied to a prop.
- Not verified: two players, a late joiner, footstep sounds by ear, and the real Sandbox duplicator and
  Blueprint tools (tests round-trip the same serialization).
