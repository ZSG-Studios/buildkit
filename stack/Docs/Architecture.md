# Stack API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

| Name | Side | Signature | Notes |
|---|---|---|---|
| `StackTool` | Shared | `ToolMode`, ClassName `stack` | The toolgun tool. Stable class name. |
| `StackHostHooks.Probe` | Shared (set on host) | `Func<Connection, GameObject, string>` | Host hook. Returns null or a refusal reason code. |
| `StackHost.Hooks()` | Shared | `StackHostHooks` | Filled in by `Server/StackServerHost.server.csx` on the host; hooks are null on clients. |
| `StackLook` | Shared | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `StackRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |
