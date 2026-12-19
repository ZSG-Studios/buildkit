# Stack API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

| Name | Side | Signature | Notes |
|---|---|---|---|
| `StackTool` | Shared | `ToolMode`, ClassName `stack` | The toolgun tool. Stable class name. |
| `IStackHost` | Shared | `string Probe( Connection caller, GameObject target )` | Host contract. Returns null or a refusal reason code. |
| `StackHost.Current` | Host | `IStackHost` | Set by `Server/StackHost.server.csx`. Null on clients. |
| `StackLook` | Shared | `Valid`, `Invalid`, `Accent`, `Ghost( bool )`, `Crosshair( Painter, Vector2, bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `StackRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |
