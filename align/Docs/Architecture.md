# Align API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

| Name | Side | Signature | Notes |
|---|---|---|---|
| `AlignTool` | Shared | `ToolMode`, ClassName `align` | The toolgun tool. Stable class name. |
| `IAlignHost` | Shared | `string Probe( Connection caller, GameObject target )` | Host contract. Returns null or a refusal reason code. |
| `AlignHost.Current` | Host | `IAlignHost` | Set by `Server/AlignHost.server.csx`. Null on clients. |
| `AlignLook` | Shared | `Valid`, `Invalid`, `Accent`, `Ghost( bool )`, `Crosshair( Painter, Vector2, bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `AlignRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |
