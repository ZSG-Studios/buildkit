# Blueprint API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

| Name | Side | Signature | Notes |
|---|---|---|---|
| `BlueprintTool` | Shared | `ToolMode`, ClassName `blueprint` | The toolgun tool. Stable class name. |
| `IBlueprintHost` | Shared | `string Probe( Connection caller, GameObject target )` | Host contract. Returns null or a refusal reason code. |
| `BlueprintHost.Current` | Host | `IBlueprintHost` | Set by `Server/BlueprintHost.server.csx`. Null on clients. |
| `BlueprintLook` | Shared | `Valid`, `Invalid`, `Accent`, `Ghost( bool )`, `Crosshair( Painter, Vector2, bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `BlueprintRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |
