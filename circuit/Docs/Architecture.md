# Circuit API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

| Name | Side | Signature | Notes |
|---|---|---|---|
| `CircuitWireTool` | Shared | `ToolMode`, ClassName `circuit_wire` | The toolgun tool. Stable class name. |
| `CircuitHostHooks.Probe` | Shared (set on host) | `Func<Connection, GameObject, string>` | Host hook. Returns null or a refusal reason code. |
| `CircuitHost.Hooks()` | Shared | `CircuitHostHooks` | Filled in by `Server/CircuitServerHost.server.csx` on the host; hooks are null on clients. |
| `CircuitLook` | Shared | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `CircuitRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |
