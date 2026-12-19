# Blueprint API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

| Name | Side | Signature | Notes |
|---|---|---|---|
| `BlueprintTool` | Shared | `ToolMode`, ClassName `blueprint` | The toolgun tool. Stable class name. |
| `BlueprintHostHooks.Probe` | Shared (set on host) | `Func<Connection, GameObject, string>` | Host hook. Returns null or a refusal reason code. |
| `BlueprintHost.Hooks()` | Shared | `BlueprintHostHooks` | Filled in by `Server/BlueprintServerHost.server.csx` on the host; hooks are null on clients. |
| `BlueprintLook` | Shared | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `BlueprintRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |
