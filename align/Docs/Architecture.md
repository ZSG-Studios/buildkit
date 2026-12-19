# Align API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

| Name | Side | Signature | Notes |
|---|---|---|---|
| `AlignTool` | Shared | `ToolMode`, ClassName `align` | The toolgun tool. Stable class name. |
| `AlignHostHooks.Probe` | Shared (set on host) | `Func<Connection, GameObject, string>` | Host hook. Returns null or a refusal reason code. |
| `AlignHost.Hooks()` | Shared | `AlignHostHooks` | Filled in by `Server/AlignServerHost.server.csx` on the host; hooks are null on clients. |
| `AlignLook` | Shared | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `AlignRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |
