# Circuit API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs.

| Name | Side | Signature | Notes |
|---|---|---|---|
| `CircuitWireTool` | Shared | `ToolMode`, ClassName `circuit_wire` | The toolgun tool. Stable class name. |
| `ICircuitHost` | Shared | `string Probe( Connection caller, GameObject target )` | Host contract. Returns null or a refusal reason code. |
| `CircuitHost.Current` | Host | `ICircuitHost` | Set by `Server/CircuitHost.server.csx`. Null on clients. |
| `CircuitLook` | Shared | `Valid`, `Invalid`, `Accent`, `Ghost( bool )`, `Crosshair( Painter, Vector2, bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |
| `CircuitRefuse.Send` | Host | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal to a player. |
