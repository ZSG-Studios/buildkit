# Buildkit | Safeguard

[Steam Workshop release](https://steamcommunity.com/sharedfiles/filedetails/?id=3860503892) · [DEV build](https://steamcommunity.com/sharedfiles/filedetails/?id=3860503645)

Enable one edition per session. Install the same edition on all peers.

Open **Utilities → Safeguard → Sharing** to choose another player. Aim at an owned, unpaid prop and refresh the selection. Choose **Axis locks**, **Collisions** or **Keypad** for that prop, or trust the player across eligible builds. Keypad starts off and lets a guest use automatic code entry on compatible devices. To end access, revoke Keypad in every scope where you granted it. Revoke each permission separately or clear both scopes with **Revoke all**. Admins can edit grant limits, ghosting, damage, movement and pickup rules in **Utilities → Safeguard → Server**. Review the slow-frame action before selecting Remove, which can destroy builds.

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

Mount `safeguard.sbproj` on facepunch.sandbox. It has no companion addon dependencies. The Safeguard scene systems start the host listener and local view on the first active game update. Integrations can retrieve them with `SafeguardHost.For( Scene )` on the host and `SafeguardGhostView.For( Scene )` on each peer. Repeated calls reuse the scene instances.

The listener observes post-spawn and post-tool created roots. A custom spawner outside these events should call TrackSpawn once after building the hierarchy. Only supply newly created roots from a trusted host creation path. Never expose registration, MarkPaid or Install to a client. The ledger refuses unknown roots, changes to tracked membership, foreign ownership, protected objects and stale sessions. One exception allows host-only link metadata to appear or disappear. An untracked child with no children of its own must have `NetworkMode.Never`, the `NotNetworked` flag and exactly one `ManualLink`. Its only other permitted component is one `Ownable` matching the root owner. The child never becomes an editable member. Ownership survives neither a new session nor a new scene. The addon leaves disconnected objects in place.

The Sandbox collision spam guard needs a host adapter that calls `SafeguardPropSafety.RecordCollision()` once per collision start. The compiled physics implementation receives collision events directly.

### Buildkit Play

Play binds `BuildkitSafeguardBridge.Install()` to each scene's current host, including maps without a test meter. This bridge belongs to Play. The four building addons can load independently. A host using the bridge still checks stock ownership and tool permissions. The bridge can veto an edit or duplication of a tracked root. It preserves the existing behavior for untracked objects and refuses stale registrations.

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

Sandbox's pre-tool event lacks the complete affected target set. It can cancel a tool, but cannot authorize an individual mutation. Stock HasAccess, physgun, context, undo and wiring paths retain their own rules. This addon cannot enforce Can on code that never calls it or widen a stock refusal. Check every affected root before a multi-root edit. Delegated checks conservatively refuse cross-root joints, manual links, ropes and cleanup attachments, including incoming links. They scan the scene, so call them at action time, outside per-frame previews. Custom link types require an additional host veto. Game-specific role, economy, cleanup and UI policies remain with the consuming host.
