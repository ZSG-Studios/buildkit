# Safeguard integration API

Choose the entry point that matches your host. The Sandbox addon loads scripts from `Assets/safeguard`. A compiled game can link all `Assets/Code/Core/*.Server.cs` files and import `Buildkit.Safeguard`. Keep one authority for each decision. Do not ship the compiled core or test fixtures inside the Sandbox addon.

## Server decisions

For a new prop, register ownership from the authenticated spawn result. For an existing prop, resolve the caller, root and affected children on the host. Keep Sandbox ownership, reach, target, quota and game rules in place. Check all affected targets before the first write. After waiting for a frame, a job queue or another callback, resolve and check again. A preview grants no rights.

| Operation | Sandbox action | Compiled action | Can the owner delegate it? |
|---|---|---|---|
| Change an existing build | `SafeguardAction.Edit` | `PropAction.Edit` | No |
| Change axis locks | `SafeguardAction.AxisLocks` | `PropAction.AxisLocks` | Yes |
| Change collisions | `SafeguardAction.Collisions` | `PropAction.Collisions` | Yes |
| Remove | `SafeguardAction.Delete` | `PropAction.Delete` | No |
| Copy a source | `SafeguardAction.Duplicate` | `PropAction.Duplicate` | No |
| Automatic keypad entry | `SafeguardAction.Keypad` | Sandbox only | Yes, explicit grants only |

Map actions explicitly in game adapters. Never turn an unknown operation into an edit or accept an owner ID from a client. A change to collisions gives no permission to duplicate or delete. A paid build refuses both of those actions even for its owner.

## Keypad entry

The Sandbox server publishes `buildkit.safeguard.v1.keypad` in `Game.Scripting.Globals` as a `System.Func<Connection, GameObject, bool>`. A compatible device can look up this optional callback at use time. Pass the authenticated caller and the exact tracked keypad or fitted door root. Keep device validation, range, ownership and normal code entry in the consumer. An absent service or refusal gives no automatic guest entry.

`ledger.AllowsKeypad(caller, target)` checks guest access only. The target must be active, current and unpaid. Only an unexpired Keypad grant on the root or trust from its owner can authorize the caller. The host veto still applies. Axis locks, collisions and the general grant callback never authorize code entry. A wired keypad can accept input without conferring any rights over linked objects. Use `SetGrant` or `Trust` with `SafeguardAction.Keypad` and pass `false` to revoke the matching scope. Revoke both if both apply.

## Game-specific Utilities

Safeguard shows **Sharing** to players and **Server** to admins by default. At game startup, use the same exact lowercase IDs on the host and every client. For example, a game that manages its own sharing controls can keep the admin page available.

```cs
SafeguardGameItems.Exclude( new[] { "sharing" } );
```

- `sharing` hides player permissions and blocks Utilities requests to grant, revoke or clear access. Replies omit the selected prop and grant details.
- `server` hides the admin controls, omits server settings from replies and denies Utilities rule changes even for admins.
- Exclude both to hide the entire page. The host rejects requests even from an outdated client.

Exclusions accumulate for the script lifetime. They leave existing grants, ownership enforcement, physics protections and trusted host APIs intact. For temporary restrictions, call `SafeguardGameItems.Restrict( ids )` and invoke the returned action in `finally` to release that scope only.

Use [`SafeguardGameItems.Allows( id )`](Assets/safeguard/Shared/SafeguardGameItems.csx) to check a section before showing a custom control. The result describes section availability only. The host still checks admin permission for server rules. A temporary restriction cannot override an earlier exclusion or another active restriction. Releasing it twice is harmless.

`Exclude` returns false and `Restrict` returns null for a null array or a blank or untrimmed entry. Both validate the whole array before applying it. IDs are case-sensitive, so `"Sharing"` will not hide `"sharing"`.

## Sandbox Utilities

Open **Utilities → Safeguard → Sharing**. Choose a connected player. Aim at an owned, unpaid prop and select **Refresh** for that prop. The server traces up to 512 units and checks the same root again on every change. A trusted builder grant instead covers eligible props across the owner’s session. Revoke the two scopes independently or confirm **Revoke all** to clear both. New grants expire after five minutes by default. A disconnect ends the recipient’s grants.

The **Server** controls require Sandbox admin permission. The server checks this on each change. Rules belong to the active scene. Lowering the recipient cap can remove grants. The slow-frame guard defaults to freezing unheld moving props. Selecting **Remove** requires a second confirmation because it can destroy builds.

Use the ledger methods below for game integrations. The Utilities transport only serves the signed-in player. Its caller-only reply includes the caller’s own grant state and, for authorized admins, active rule values. The menu never supplies the acting identity. A displayed grant is a snapshot. Always recheck the action at the time of the change.

## Sandbox scripts

The `SafeguardStartup` and `SafeguardViewStartup` scene systems automatically initialize the host ledger and local view on the first active game update. Use `SafeguardHost.For( Scene )` to obtain the host ledger once the scene is active. Keep the returned ledger for that scene. On a scene change, retire the old binding and install the new one. Do not create an empty replacement ledger during a failed check.

```cs
// Server callback with a live scene, authenticated caller and resolved target.
// 'ledger' is the instance captured at host scene startup.
if ( !ledger.IsValid() || !ledger.Active ) return;
if ( !OwnableExtensions.HasAccess( target, caller ) ) return;
if ( !ledger.Can( caller, target, SafeguardAction.Collisions ) ) return;
// Apply only the validated collision change.
```

| Call | Meaning |
|---|---|
| `TrackSpawn(root, actor)` | Register a fresh root after its hierarchy is complete. Use this for trusted spawners outside the post-spawn and post-tool events. |
| `Owner(target)` | Look up the live owner of a registered member. Missing or stale membership returns no owner. |
| `Can(caller, target, action)` | Require positive authority over a tracked target. Unknown targets fail. |
| `AllowsExisting(caller, target, action)` | Add a veto to a tool that already checks stock permissions. Valid untracked targets remain subject to the original tool rules. A new parent cannot hide tracked descendants. |
| `SetGrant(caller, target, recipient, action, allow)` | Grant or revoke one action on a tracked build. |
| `Trust(caller, recipient, action, allow)` | Grant or revoke one action across eligible builds for the session. |
| `RevokeAll(caller)` | Clear the owner's build grants and trusted builders. |
| `MarkPaid(target)` | Clear the build's direct grants and prevent delegation, deletion and duplication through the ledger. |
| `Install(deny, allow, tool)` | Replace the host callbacks together. True from deny vetoes the action. Allow can grant only axis locks and collisions. The tool callback checks the tool and caller. Pass null for an unused callback. |

The Sandbox defaults are 300 seconds and eight recipients per grant table. One recipient occupies one slot even with both actions. Renewal starts a new duration. Revoking a direct grant does not cancel a separate trust grant. Use `RevokeAll` when both must end.

A tool event does not carry every affected object. Use the event for tool admission and the ledger for the individual targets. Physical delegation checks inspect connected objects. Run them when an action is attempted, outside continuous previews. A game adding its own connection types must check those relationships too.

### Changing a tracked hierarchy

`TrackSpawn` records the original members of a build. Keep the same root and owner for later calls. Adding an ordinary child, removing a recorded member or moving it under another root invalidates the membership check. Calling `TrackSpawn` again does not authorize a changed hierarchy.

A narrow exception covers transient [ManualLink metadata](Assets/safeguard/Server/SafeguardBuild.server.csx). The leaf must be a non-root descendant with no children, `NetworkMode.Never` and `GameObjectFlags.NotNetworked`. It may contain only one `ManualLink` and optionally one `Ownable` for the same owner. It receives no membership or grants. A destroyed child still attached to the build fails validation. When retiring a link your adapter owns, detach the verified metadata leaf before deferred destruction or wait for removal to complete before rechecking.

Test a legitimate link, then a leaf with an extra component or a different owner. Verify the latter blocks the edit and no action is granted on the link itself.

## Optional Buildkit adapter

The [Play bridge](../play/Assets/Server/BuildkitSafeguardBridge.server.csx) is a consumer example. Bind only the tools present in your host. The generated guards depend on engine types alone. Each exposes `Current()`, `Install(callback)` and `Allows(caller, target, duplicate)`.

```cs
// Bind at scene startup. Capture the ledger, then fail closed if it retires.
var ledger = SafeguardHost.For( Game.ActiveScene );
BlueprintBuildGuard.Install( ( actor, target, duplicate ) =>
    ledger.IsValid() && ledger.Active && ledger.Scene == Game.ActiveScene &&
    ledger.AllowsExisting( actor, target,
        duplicate ? SafeguardAction.Duplicate : SafeguardAction.Edit ) );
```

| Consumer | Decision to check |
|---|---|
| Blueprint | Duplicate each copy source. Check edits to an existing paste support. |
| Stack | Duplicate the source and check existing weld targets again during the job. |
| Align | Check the clicked object and the root that moves. |
| Circuit | Check existing targets touched by edits and door attachments. |
| Access | Door access uses the separate door permission API. A prop grant never unlocks a door. |

Each guard holds one callback. When temporarily installing one, keep the prior callback and restore it only while you still own the binding. A null callback leaves the tool's normal checks in force. A throwing or recursively invoked callback fails closed. The bridge is host code and is not bundled into each tool.

## Sandbox physics and ghost rendering

The scene's host ledger owns `ledger.Physics`. Use its public methods from trusted server code. Leave the update hooks and disposal to the host component.

| Call | Intended use |
|---|---|
| `ledger.Physics.Track(prop)` | Register an eligible physics prop. Successful ledger registration already requests tracking. Tracking alone does not grant editing permission. |
| `ledger.Physics.Protect(fixture)` | Mark a server-selected fixture and remove it from the ordinary prop population. Never let a client choose fixtures. |
| `ledger.Physics.RegisterPickup(root, kind, absorb, expire)` | Register a host-managed pickup. The surviving pickup's absorb callback accepts the other root. Return true only after transferring its contents. The service destroys the absorbed root and calls the expiry callback with a reason on expiry. |
| `ledger.Physics.Rules` | Read the current scene's physics policy. Review the lag action with the server owner before enabling destructive removal. |

Configure the same ghost settings on every peer before the first read. Each peer can retrieve its local view through `SafeguardGhostView.For( Scene )`. The host controls physics decisions. Visual opacity alone never grants a permission.

Sandbox scripts require a host adapter to count collisions. Forward each collision start once to the tracked root’s `SafeguardPropSafety.RecordCollision()`. Without this event feed, the collision spam threshold cannot trigger. Utilities omits that setting. The compiled `SafeguardProp` receives collision starts directly.

## Compiled game hosts

Create one `PropPolicy` per spawned root and one `TrustedBuilders` per live host scene. The [constructor example](README.md#compiled-host-integration) shows the scene, current-ledger, enablement, offline, settings, lookup and coverage callbacks. Supply a monotonic host clock through `ShareWindow`. Keep the complete connected-build check in the host, including incoming links. A single owner must cover every related target.

- Use `PropPolicy.SetGrant` and `Can` for per-root rights. Pass a fresh policy to a pasted root. Keep paid state and grants local to their original root.
- Use `TrustedBuilders.Grant`, `Allows`, `Revoke` and `RevokeAll` for session trust. Pass the authenticated connection, and use the recipient account when revoking.
- Call `InvalidateCheck()` if an authorization input changes during traversal. Call `Disconnect(connection)` on leave and `Dispose()` on scene retirement.
- Keep role, economy, property and staff decisions in the host. A UI adapter must translate only the two supported sharing actions.

## Verification

After changing Utilities captions in `safeguard.lang`, run `tools/Safeguard/Generate.ps1`. Verify with `tools/Safeguard/Generate.ps1 -Check`. Run `pwsh -NoProfile -File safeguard/Tests/Test-Core.ps1` for compiled policy checks. Run `tools/Test.ps1 -Only safeguard,integration -Filter Safeguard` in the shared Play project for the mounted checks. The mode test uses real tool components and synthetic event data. The bridge test checks all four vetoes against tracked and untracked objects, including duplicate requests for a paid prop. Confirm actual owner and guest behavior separately before claiming multiplayer support.

See [Physics](Physics.md) for fixture and pickup integration and [Ghosted props](README.md#ghosted-props) for client presentation.
