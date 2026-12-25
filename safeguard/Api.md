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

## Host game settings

A host game's own server script sets Safeguard at run time. No Sandbox Extender is involved. `SafeguardHost.For( Game.ActiveScene )` returns the ledger. Each new scene, save load or map change makes a new one with the defaults and the owner's saved Utilities changes, so set your values again whenever the ledger you hold is gone. Values you set after `For` returns replace the owner's; a later change in Utilities replaces yours.

```cs
var ledger = SafeguardHost.For( Game.ActiveScene );
if ( !ledger.IsValid() ) return;
ledger.Physics.Rules.MaxUnfrozenPerPlayer = 60;
ledger.LockPicking = false;
ledger.SetSavedRule( "Limit", 4 ); // bounds checked
```

`SetSavedRule(key, value)` checks the same bounds as Utilities, takes switches as `0` or `1` and returns false for a refused value. Despite its name it saves nothing. `AppendRuleValues(list)` adds the current values as `key=value` lines. Writing a property directly skips the bounds.

| Where | Switches | Numbers (bounds in Utilities) |
|---|---|---|
| `ledger` | `Protection`, `LockPicking` | `Seconds` (1–86400), `Limit` (0–64; set it with `SetSavedRule` or `ApplyLimit`) |
| `ledger.Physics.Rules` | `Enabled`, `BlockPropDamage`, `BlockSpawnedDamage`, `AllowVehicleDamage`, `ThrowLimit` | `MaxThrowSpeed` (50–10000, not above `FreezeThrowAbove` unless that is 0), `FreezeThrowAbove` (0, or `MaxThrowSpeed` to 50000) |
| `ledger.Physics.Rules` | `Ghosting`, `GhostOnSpawn`, `GhostHeld`, `AntiPush`, `AntiSurf`, `AntiClimb` | `GhostHeldRadius`, `PushSpeed`, `SurfSpeed` (0–5000) |
| `ledger.Physics.Rules` | `ProtectFixtures`, `Guards` | `MaxUnfrozenPerPlayer` (0–10000), `MaxUnfrozenTotal` (0–100000), `LagFrameMs` (0–10000), `LagFrames` (1–600), `LagAction` (`SafeguardLagAction.Freeze` or `Remove`; `0` or `1` by key) |
| `ledger.Physics.Rules` | `Pickups` | `PickupLifetime` (0–86400), `PickupMergeRadius` (0–2000), `PickupAreaRadius` (0–10000), `PickupsPerArea` (0–1000), `MaxPickupsTotal` (0–10000), `PickupMaxSpeed` (0–10000) |
| `ledger.Physics.Rules` | | `CollisionSpamPerSecond` (default 80; property only, no key). It acts only on collisions you report with `SafeguardPropSafety.RecordCollision()`. |

`SafeguardHostPolicy` and `ledger.Install` work as before ([Extensions and boundaries](README.md#extensions-and-boundaries)), and a `Deny` there also applies to the protection. No grant opens a build to another player's physgun or tools. Unowned props, and those of a player who left, are free for everyone as in Sandbox. Every rule here works in plain Sandbox. Gone with the Extender: console-saved settings, stopping damage and breaking, and counting collisions without a host. What is blocked for other players is listed under [What Safeguard protects](README.md#what-safeguard-protects).

## Sandbox Utilities

Open **Utilities → Safeguard → Sharing**. Choose a connected player. Aim at an owned, unpaid prop and select **Refresh** for that prop. The server traces up to 512 units and checks the same root again on every change. A trusted builder grant instead covers eligible props across the owner’s session. Revoke the two scopes independently or confirm **Revoke all** to clear both. New grants expire after five minutes by default. A disconnect ends the recipient’s grants.

The **Server** controls require Sandbox admin permission. The server checks this on each change. Rules belong to the active scene. Lowering the recipient cap can remove grants. The slow-frame guard defaults to freezing unheld moving props. Selecting **Remove** requires a second confirmation because it can destroy builds.

Use the ledger methods below for game integrations. The Utilities transport only serves the signed-in player. Its caller-only reply includes the caller’s own grant state and, for authorized admins, active rule values. The menu never supplies the acting identity. A displayed grant is a snapshot. Always recheck the action at the time of the change.

## Sandbox scripts

The `SafeguardStartup` and `SafeguardViewStartup` scene systems keep a host ledger and local view in the active game scene, including after a save load or map change. Use `SafeguardHost.For( Scene )` to obtain the host ledger once the scene is active. Keep the returned ledger for that scene. On a scene change, retire the old binding and install the new one. Do not create an empty replacement ledger during a failed check.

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
| `SetSavedRule(key, value)` | Set one server rule on the host, within the Utilities bounds. `AppendRuleValues` lists the keys. |
| `TrackSpawn(root, actor)` | Register a fresh root after its hierarchy is complete. Use this for trusted spawners outside the post-spawn and post-tool events. |
| `Owner(target)` | Look up the live owner of a registered member. Missing or stale membership returns no owner. |
| `Can(caller, target, action)` | Require positive authority over a tracked target. Unknown targets fail. |
| `AllowsExisting(caller, target, action)` | Add a veto to a tool that already checks stock permissions. A restored target with an owned `Ownable` is registered to that owner first. A build whose owner has left is forgotten. Other valid untracked targets remain subject to the original tool rules. A new parent cannot hide tracked descendants. |
| `SetGrant(caller, target, recipient, action, allow)` | Grant or revoke one action on a tracked build. |
| `Trust(caller, recipient, action, allow)` | Grant or revoke one action across eligible builds for the session. |
| `RevokeAll(caller)` | Clear the owner's build grants and trusted builders. |
| `MarkPaid(target)` | Clear the build's direct grants and prevent delegation, deletion and duplication through the ledger. |
| `Install(deny, allow, tool)` | Replace the host callbacks together. True from deny vetoes the action. Allow can grant only axis locks and collisions. The tool callback checks the tool and caller. Pass null for an unused callback. |
| `Install(policy)` | The same three decisions as a `SafeguardHostPolicy` object with `Deny`, `Allow` and `Admit`. It survives a script reload; delegates keep running the old code or are dropped, and a dropped veto or tool check then refuses. |

The Sandbox defaults are 300 seconds and eight recipients per grant table. One recipient occupies one slot even with both actions. Renewal starts a new duration. Revoking a direct grant does not cancel a separate trust grant. Use `RevokeAll` when both must end.

A tool event does not carry every affected object. Use the event for tool admission and the ledger for the individual targets. Physical delegation checks inspect connected objects. Run them when an action is attempted, outside continuous previews. A game adding its own connection types must check those relationships too.

### Changing a tracked hierarchy

`TrackSpawn` records the members of a build. Keep the same root and owner for later calls. When the hierarchy changes, the record is built again at the next check: added parts that nobody else owns join, removed parts are forgotten, and a part moved under an object that is not the owner's stays refused. An added object that belongs to someone else, or an added body with no owner, makes the build refuse until it is gone.

A narrow exception covers transient [ManualLink metadata](Assets/safeguard/Server/SafeguardBuild.server.csx). The leaf must be a non-root descendant with no children, `NetworkMode.Never` and `GameObjectFlags.NotNetworked`. It may contain only one `ManualLink` and optionally one `Ownable` for the same owner. It receives no membership or grants. A child waiting to be destroyed is passed over.

A leaf with more on it is an ordinary part of the build. Test a legitimate link, then one owned by someone else: the latter must block the edit, and no action is granted on the link itself.

## Optional Buildkit adapter

The [Play bridge](../play/Assets/Server/BuildkitSafeguardBridge.server.csx) is a consumer example. Bind only the tools present in your host. The generated guards depend on engine types alone. Each takes a rule object with `Use(rule)` and exposes `Rule()` and `Allows(caller, target, duplicate)`. `Install(func)` and `Current()` are the older delegate form, which still works.

```cs
public sealed class BlueprintSafeguardRule : BlueprintBuildRule
{
    public override bool Allows( Connection actor, GameObject target, bool duplicate )
    {
        var ledger = SafeguardHost.For( Game.ActiveScene );
        return ledger.IsValid() && ledger.Active && ledger.Scene == Game.ActiveScene &&
            ledger.AllowsExisting( actor, target,
                duplicate ? SafeguardAction.Duplicate : SafeguardAction.Edit );
    }
}

BlueprintBuildGuard.Use( new BlueprintSafeguardRule() );
```
| Consumer | Decision to check |
|---|---|
| Blueprint | Duplicate each copy source. Check edits to an existing paste support. |
| Stack | Duplicate the source and check existing weld targets again during the job. |
| Align | Check the clicked object and the root that moves. |
| Circuit | Check existing targets touched by edits and door attachments. |
| Sign | Check edits to the surface a new screen goes on, and to the screen being changed. |
| Surface | Check edits to the prop whose look changes. |
| Access | Door access uses the separate door permission API. A prop grant never unlocks a door. |

Each guard holds one rule. When temporarily replacing it, keep the previous `Rule()` and restore it only while you still own the binding. With nothing installed the tool's normal checks remain in force. A throwing or recursively invoked rule fails closed. The bridge is host code and is not bundled into each tool.

**A rule installed with `Use` survives a script reload.** A delegate installed with `Install(func)` can be dropped by one. A guard that loses what was installed refuses every action until something is installed again. Passing null on purpose restores standalone behavior.
## Sandbox physics and ghost rendering

The scene's host ledger owns `ledger.Physics`. Use its public methods from trusted server code. Leave the update hooks and disposal to the host component.

| Call | Intended use |
|---|---|
| `ledger.Physics.Track(prop)` | Register an eligible physics prop. Successful ledger registration already requests tracking. Tracking alone does not grant editing permission. |
| `ledger.Physics.Protect(fixture)` | Mark a server-selected fixture and remove it from the ordinary prop population. Never let a client choose fixtures. |
| `ledger.Physics.RegisterPickup(root, kind, hooks)` | Register a host-managed pickup with a `SafeguardPickupHooks` object, which survives a script reload. The surviving pickup's `Absorb` accepts the other root. Return true only after transferring its contents. `Expire` records the loss before the pickup is destroyed; if it throws, the pickup is kept and tried again after 30 seconds. `RegisterPickup(root, kind, absorb, expire)` with delegates still works. A reload can drop them, and a pickup whose expiry delegate was lost is kept. |
| `ledger.Physics.Rules` | Read the current scene's physics policy. Review the lag action with the server owner before enabling destructive removal. |

Configure the same ghost settings on every peer before the first read. Each peer can retrieve its local view through `SafeguardGhostView.For( Scene )`. The host controls physics decisions. Visual opacity alone never grants a permission.

Sandbox gives addons no collision events, so a host game which has them, such as DarkRP Next, calls `SafeguardPropSafety.RecordCollision()` once per collision start, and a root over `CollisionSpamPerSecond` is frozen. The compiled `SafeguardProp` receives collision starts directly.

## Compiled game hosts

Create one `PropPolicy` per spawned root and one `TrustedBuilders` per live host scene. The [constructor example](README.md#compiled-host-integration) shows the scene, current-ledger, enablement, offline, settings, lookup and coverage callbacks. Supply a monotonic host clock through `ShareWindow`. Keep the complete connected-build check in the host, including incoming links. A single owner must cover every related target.

- Use `PropPolicy.SetGrant` and `Can` for per-root rights. Pass a fresh policy to a pasted root. Keep paid state and grants local to their original root.
- `PropPolicy` grants follow the account, so they still apply after a recipient reconnects, until they expire or the owner revokes them. To end them on leave, revoke them on each prop.
- Use `TrustedBuilders.Grant`, `Allows`, `Revoke` and `RevokeAll` for session trust. Pass the authenticated connection, and use the recipient account when revoking.
- `TrustedBuilders.Allows` answers for shared builders only and returns false for the owner. Check the owner and any staff rule separately.
- Call `InvalidateCheck()` if an authorization input changes during traversal. Call `Disconnect(connection)` on leave and `Dispose()` on scene retirement.
- Keep role, economy, property and staff decisions in the host. A UI adapter must translate only the two supported sharing actions.

## Verification

After changing Utilities captions in `safeguard.lang`, run `tools/Safeguard/Generate.ps1`. Verify with `tools/Safeguard/Generate.ps1 -Check`. Run `pwsh -NoProfile -File safeguard/Tests/Test-Core.ps1` for compiled policy checks. Run `tools/Test.ps1 -Only safeguard,integration -Filter Safeguard` in the shared Play project for the mounted checks. The mode test uses real tool components and synthetic event data. The bridge test checks all six vetoes against tracked and untracked objects, including duplicate requests for a paid prop. Confirm actual owner and guest behavior separately before claiming multiplayer support.

See [Physics](Physics.md) for fixture and pickup integration and [Ghosted props](README.md#ghosted-props) for client presentation.
