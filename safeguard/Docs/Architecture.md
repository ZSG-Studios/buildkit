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

## Held props on the Sandbox host

On each fixed step, [SafeguardGhosting](../Assets/safeguard/Server/SafeguardGhosting.server.csx) rebuilds a set of held roots from player carries and active physguns. A valid grab counts while active or pulling. A valid hover counts only while pulling. Both states can contribute different roots in the same step. A child body contributes its root, and repeated references count once. Each tracked prop then checks membership in the set when it evaluates ghosting.

## Utilities contract

The [game policy](../Api.md#game-specific-utilities) controls the `sharing` and `server` sections independently. When the policy revision changes, the visible panel clears its selection and pending confirmations before requesting fresh data. The host checks section availability before resolving a target or applying a change. With Sharing hidden, an authorized admin receives an empty target and no grant rows. With Server hidden, replies omit rule values. A caller with neither section receives a denial even for a read.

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

For `prop` and `trust`, use `locks`, `collisions` or `keypad` with `1` to grant or `0` to revoke. The transport derives the acting connection from the RPC or local host session. Only the requester receives the reply. Read `SafeguardMenu.State().Reply` when `Revision` changes. The newline-separated `key=value` snapshot includes `result`, `target` and `admin`. Large replies abbreviate repeated recipient prefixes on the wire and restore them before exposing the snapshot. Only admins receive rule values. Treat this snapshot as display data and use the host ledger for authorization.

## Compiled hosts

Link `Assets/Code/Core` for ownership and sharing. Supply live session and connected-build checks through the callbacks described in the [compiled host guide](../Api.md#compiled-game-hosts). For physics, follow the [physics API](../Physics.md) for shared and server source selection, startup configuration and pickup registration.
