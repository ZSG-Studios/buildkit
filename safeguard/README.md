# Buildkit | Safeguard

[Steam Workshop release](https://steamcommunity.com/sharedfiles/filedetails/?id=3860503892) · [DEV build](https://steamcommunity.com/sharedfiles/filedetails/?id=3860503645)

Enable one edition per session. Install the same edition on all peers.

Open **Utilities → Safeguard → Sharing** to choose another player. Aim at an owned, unpaid prop and refresh the selection. Choose **Axis locks**, **Collisions** or **Keypad** for that prop, or trust the player across eligible builds. Keypad starts off and lets a guest use automatic code entry on compatible devices. No Buildkit tool uses Axis locks or Collisions; they are for tools that ask the [API](Api.md). To end access, revoke Keypad in every scope where you granted it. Revoke each permission separately or clear both scopes with **Revoke all**. Admins can edit grant limits, lock picking, ghosting, damage, movement and pickup rules in **Utilities → Safeguard → Server**. Review the slow-frame action before selecting Remove, which can destroy builds.

Your game may provide its own controls and hide either section. If neither section is available to you, Safeguard disappears from Utilities. Existing grants still expire normally, and physics protections continue to run. Game authors can [configure the available sections](Api.md#game-specific-utilities).

See the [Safeguard API](Api.md) and [architecture guide](Docs/Architecture.md) for integration.

## Ghosted props

The local ghost view starts automatically on every peer. The host sets `safeguard_ghost` on a prop and its colliders. Each peer draws the model at 45% of its current alpha and restores the latest tint when the tag clears. The renderer’s saved tint stays unchanged.

The tag names are compatibility defaults. To replace them, call this once on every peer before the first `Current()` call or scene startup. Check its return value. Invalid settings leave defaults intact. The first read or successful configuration locks the settings for the script lifetime.

```cs
bool configured = SafeguardGhostSettings.Configure(
    "ghost_prop", "pickup", "fixture", "fixture_pass", "player", "playercontroller", true, 0.45f );
```

The last two arguments control collision rule installation and the alpha multiplier. Use distinct lowercase tags with letters, digits or underscores. The tags `solid` and `world` are reserved. If the game supplies its own collision rules, pass false.

The scene collision rules let `player` and `playercontroller` pass through ghosts and trigger `safeguard_pickup` objects. Pickups ignore each other. Fixtures tagged `safeguard_fixture` ignore ghosts and vehicles tagged `safeguard_fixture_pass`. These rules run independently of the optional tool bridge.

Compiled hosts can use the [physics API](Physics.md) and configuration examples instead of the Sandbox physics scripts. Use one physics implementation per game.

## Compiled host integration

Link every `Assets/Code/Core/*.Server.cs` file into a compiled game and import `Buildkit.Safeguard`. Use the supplied PropAction enum throughout the consuming game. These files are source for compiled hosts only. The Sandbox addon runs the scripts under `Assets/safeguard`.

* `PropPolicy` checks a `PropAction` for one root. `PropDepartures` tracks offline grace periods.
* `PropShares` applies each `ShareWindow` and returns a `ShareResult` for grant changes.
* `TrustedBuilders` binds trust to live sessions and checks the host’s connected-build policy.

Construct once per host scene. The last callback must validate **all** targets against one snapshot of the connected build, including incoming links. For a ledger with the original scene methods use this adapter inside its constructor.

```cs
Builders = new TrustedBuilders( scene, () => Get( scene ) == this, () => Enabled,
    departed.Offline, ShareSettings, Policy, (owner, target, related) =>
    {
        var eligible = EligibleBuilds( id => id == owner );
        bool Covered( GameObject go ) => go.IsValid() && !go.IsDestroyed && go.Scene == scene
            && go.Root.IsValid() && eligible.ContainsKey( go.Root ) && AttributedTo( go, owner );
        return Covered( target ) && related.All( Covered );
    } );
```

Call Disconnect on leave, InvalidateCheck on authorization changes during traversal, and Dispose on scene release. Supply monotonic host time to ShareWindow. Use one new PropPolicy per spawn. MarkPaid clears shares and prevents delete and duplication.

## Sandbox addon

Mount `safeguard.sbproj` on `facepunch.sandbox`. It has no companion addon dependencies. The Safeguard scene systems start the host listener and local view on the first active game update. Integrations can retrieve them with `SafeguardHost.For( Scene )` on the host and `SafeguardGhostView.For( Scene )` on each peer. Repeated calls reuse the scene instances.

The listener observes post-spawn and post-tool created roots. A custom spawner outside these events should call TrackSpawn once after building the hierarchy. Only supply newly created roots from a trusted host creation path. Never expose registration, MarkPaid or Install to a client. The ledger refuses unknown roots, foreign ownership, protected objects and stale sessions. A build changed by welds, wires, copies or undo is recorded again from what is there. It is refused when something in it belongs to someone else, a separate physics body with no owner was added to it, its owner has changed or left, or the part asked about left it for an object that is not the owner's. Players sitting on a build are ignored. Host-only link metadata is never part of the record. Link metadata is a child with no children of its own, `NetworkMode.Never`, the `NotNetworked` flag, exactly one `ManualLink` and at most one `Ownable` matching the root owner. It never becomes an editable member. The ledger itself survives neither a new session nor a new scene; a restored build is registered again from its `Ownable`. Grants and paid marks are not restored. The addon leaves disconnected objects in place.

The collision guard works only for a host game that hears collisions itself and calls `SafeguardPropSafety.RecordCollision()` once per start; Sandbox addons cannot hear them. It freezes a player-made prop over the limit, 80 a second by default, and tells its owner. The world, players, and anything joined to a seat or vehicle someone is using are never frozen.

### Server rules

Rules the server owner changes in Utilities are saved on the host, in `safeguard/rules.txt` in the game's data folder, and applied again after every restart, map change and load. Change the rule back to undo it, or delete the file. Changes by other admins last until the next of those. (not yet checked in game)

### What Safeguard protects

**Protect builds** is on by default, under **Utilities → Safeguard → Server → Access**. The host and admins are exempt, and a refused player gets one notice at most every two seconds. (not yet checked with a second player)

| Another player tries to | Result |
|---|---|
| Grab, freeze, unfreeze, pull or launch your build with the physgun | Blocked by Safeguard on the host, including builds welded or roped to yours |
| Pick your prop up with Use | Blocked by Safeguard |
| Point the tool gun at your build (remover, colour, material, attachments and so on) | Blocked by Safeguard. A modified game could pass a different target to the host; only Sandbox's Prop Protection stops that |
| Weld, rope or attach something to your build | Blocked by Safeguard: the host also removes a joint that reaches into it |
| Copy your build with the duplicator | Refused by their own game only; a modified game can copy it |
| Use the context menu, the Inspector (delete, break, ignite) or Sandbox's own wires on your build | Only Sandbox's Prop Protection |
| Shoot, burn or break your prop | Not blocked. Sandbox gives addons no way to stop damage to props |
| Sit in your seat | Not blocked |

Sandbox's Prop Protection (`sandbox.ownership.checks`, off by default) covers the context menu and anything else Safeguard cannot hear; the Access page shows whether it is on. Tool actions are judged by the first thing under the crosshair, so placing or pasting your own part while aiming at another player's build is refused. Sharing covers axis locks, collisions and keypad use only, so it opens none of these. Props of a player who left are free for everyone, like unowned map and server props.
Lockpicks and hacking pads from Access open another player's door lock. Turn off **Others can pick locks** under **Utilities → Safeguard → Server → Access** to leave that to the host, admins and players with edit rights. (not yet checked in game)
### Buildkit Play

Play binds `BuildkitSafeguardBridge.Install()` to each scene's current host, including maps without a test meter. This bridge belongs to Play. The four building addons can load independently. A host using the bridge still checks stock ownership and tool permissions. The bridge can veto an edit or duplication of a tracked root. A loaded object has no spawn event, so the ledger takes its owner from the server's `Ownable` the first time it is checked: that owner can edit it, others cannot. Objects with no owner, or whose owner has left, stay open under the tool's own rules. It refuses stale registrations.

Run the following checks from the main checkout with the saved Play editor idle. The first command checks the compiled policy outside Play. The two Play suites cover Safeguard itself and its interaction with the installed tools.

```powershell
pwsh -NoProfile -File safeguard/Tests/Test-Core.ps1
./tools/Safeguard/Generate.ps1 -Check
./tools/Check.ps1 -Only safeguard -Compile
./tools/Test.ps1 -Only safeguard
./tools/Test.ps1 -Only integration -Filter Safeguard
```

The integration fixture sends synthetic tool events. Verify physical input, two-player sharing and session replacement separately.

### Host examples

Use the authenticated caller and a host-resolved target. A tool must still perform normal range, target, setting and quota checks. Repeat authorization at commit time after any asynchronous work.

```cs
var guard = SafeguardHost.For( Game.ActiveScene );
if ( !guard.IsValid() || !guard.Can( caller, target, SafeguardAction.Edit ) ) return;
// Apply the validated edit synchronously.
```

```cs
// Owner request, one root. Pass false to revoke.
guard.SetGrant( caller, target, recipient, SafeguardAction.Collisions, true );
// Owner request, all eligible roots for this session.
guard.Trust( caller, recipient, SafeguardAction.AxisLocks, true );
guard.RevokeAll( caller );
```

Set Seconds (1–86400, default 300) and Limit (0–64 recipients per table, default 8) on the host. Renewals replace the deadline. All three permissions share a recipient slot and expire independently. A zero limit clears entries on refresh. MarkPaid removes root grants, prevents delegation, and denies delete and duplicate even to the owner. Owner returns the current connection or null.

### Extensions and boundaries

Install replaces the scene's three callbacks together. A true first result vetoes the requested action. The second may grant only axis locks or collisions on unpaid builds. The third admits a held tool before it acts. Use null for an unused callback. Exceptions, recursive Can calls and callback replacement during a decision fail closed. Action numbers in order are Edit (0), AxisLocks (1), Collisions (2), Delete (3), Duplicate (4) and Keypad (5). The optional Keypad service requires an explicit player grant. See the [host API](Api.md#keypad-entry).

```cs
guard.Install(
    (actor, go, action) => go.Tags.Has( "city" ),
    null,
    (actor, mode) => !mode.GameObject.Tags.Has( "building_disabled" ) );
```

Keep optional adapters in the consuming host project. For independently shipped tools, bind an engine-type delegate there, for example `(Connection who, GameObject go) => guard.IsValid() && guard.Can( who, go, SafeguardAction.Edit )`. No addon needs to reference this package unless it uses the API.

Sandbox's pre-tool event lacks the complete affected target set. It can cancel a tool, but cannot authorize an individual mutation. Stock HasAccess, context and undo paths retain their own rules; the physgun, tool gun and carry also ask Safeguard, Circuits Wire tool included; Sandboxs own wires ask only HasAccess (see What Safeguard protects). This addon cannot enforce Can on code that never calls it or widen a stock refusal. Check every affected root before a multi-root edit. Delegated checks conservatively refuse cross-root joints, manual links, ropes and cleanup attachments, including incoming links. They scan the scene, so call them at action time, outside per-frame previews. Custom link types require an additional host veto. Game-specific role, economy, cleanup and UI policies remain with the consuming host.
