# Safeguard architecture

Safeguard gives each scene a host-owned record of builds, grants and physics state. The Sandbox addon runs scripts from `Assets/safeguard`. Compiled games can link the C# sources in `Assets/Code` under `Buildkit.Safeguard`. Choose one implementation per responsibility to avoid duplicate listeners and conflicting decisions.

## Sandbox modules

| Module | Runs on | Responsibility |
|---|---|---|
| `Server` | Host | Record authenticated spawns, check ownership and connected objects, expire grants, enforce physics rules and validate Utilities requests. |
| `Shared` | Every peer | Carry Utilities requests and private replies, configure ghost tags and install collision pairs for predicted movement. |
| `Client` | Local presentation | Show Utilities controls and apply temporary tint to tagged models. The host controls which props become ghosts. |
| `Tests` | Buildkit Play or offline test runner | Exercise host decisions, UI contracts and the compiled policy outside the shipped assets. |

Configure ghost tags consistently before the first settings read. Scene systems initialize both listeners automatically. To retrieve them once the scene is active, call `SafeguardGhostView.For( Scene scene )` on every peer and `SafeguardHost.For( Scene scene )` on the host. Bind extensions to the returned ledger for that scene. The host owns its physics hooks and their disposal.

## Authorizing a change

For custom spawners, call `TrackSpawn( GameObject root, Connection actor )` after creating the hierarchy on the host. Before each mutation, resolve the caller and every affected object again. Preserve stock Sandbox rights, reach and tool checks. For example, a host tool can require an explicit grant for a collision change.

```cs
if ( !ledger.IsValid() || !ledger.Can( caller, target, SafeguardAction.Collisions ) )
    return;
// Apply the validated change before yielding.
```

Recheck the entire affected set after any wait or callback. The [integration API](../Api.md) documents direct checks, action scopes and the optional Buildkit adapter. The adapter lets tools preserve stock behavior for untracked objects while refusing stale registrations. Keep adapter installation in the consuming project.

## Utilities contract

The local panel calls `SafeguardMenu.Request( string op, Guid target, Guid recipient, string key, int value )`. To refresh the current selection, send an empty target and let the host trace the caller’s aim.

```cs
SafeguardMenu.Request( "read", Guid.Empty, Guid.Empty, "", 0 );
```

| Operation | Host decision |
|---|---|
| `read` | Resolve the caller’s eligible prop and return their current grant state. |
| `prop` | Trace again and require the same owned root and a live recipient. |
| `trust` | Update the caller’s session grant for a live recipient. |
| `clear` | Revoke the caller’s grants in both scopes. |
| `rule` | Require Sandbox admin permission and validate the setting and value. |

For `prop` and `trust`, use `locks` or `collisions` with `1` to grant or `0` to revoke. The transport derives the acting connection from the RPC or local host session. Only the requester receives the reply. Read `SafeguardMenu.State().Reply` when `Revision` changes. The newline-separated `key=value` snapshot includes `result`, `target` and `admin`. Only admins receive rule values. Treat this snapshot as display data and use the host ledger for authorization.

## Compiled hosts

Link `Assets/Code/Core` for ownership and sharing. Supply live session and connected-build checks through the callbacks described in the [compiled host guide](../Api.md#compiled-game-hosts). For physics, follow the [physics API](../Physics.md) for shared and server source selection, startup configuration and pickup registration.
