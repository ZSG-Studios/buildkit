# Access API

Use the host to decide whether a held weapon can unlock a door. Access owns the timed attempt. A game provides the door policy and, for fitted hardware, a component adapter. Both live outside the client weapon code.

## Game item exclusions

All three items are available by default. At game startup run the same shared code on the host and every client. This example excludes the Hackpad and leaves the Lockpick and Camera Tablet available under the default policy.

```csharp
AccessGameItems.Exclude( new[] { "hackpad" } );
```

The case-sensitive IDs are `keys`, `lockpick`, `hackpad` and `tablet`. Both methods reject a null array or any blank or untrimmed entry before applying changes. `Exclude` returns false for invalid input and `Restrict` returns null. Unknown IDs do not match any weapon. Exclusions last for the script lifetime. For a temporary restriction, call `AccessGameItems.Restrict( ids )` and invoke the returned action in `finally`. This releases only that scope. Adding a new exclusion, entering a scope or releasing it changes `AccessGameItems.Revision()`. Any revision interrupts outstanding holds, even if a temporary restriction starts and ends between heartbeats. Releasing the same scope twice has no further effect.

Filter game-owned loadouts, shops and item lists with `AccessGameItems.Allows( id )` before offering or giving a weapon. Sandbox checks pickup and switching through the weapon. Its selector retains the active weapon and some inventory views list everything already owned. Access does not remove those entries or delete held items. The host rejects excluded use even when the weapon is already equipped. Door permissions still apply.

## Camera feeds

Circuit publishes the optional camera provider on the viewing client. A custom provider must register all four delegates in `Game.Scripting.Globals` before the tablet is raised. [AccessTabletHooks.State()](Assets/access/Client/AccessTabletHooks.csx) reads a snapshot of these bindings. Assigning fields on the returned object does not register a provider. The tablet reads the bindings again after returning to standby.

| Global key | Delegate type | Contract |
|---|---|---|
| `buildkit.feeds.v1.count` | `System.Func<int>` | Count cameras the local player can list. A missing delegate or zero count leaves the display empty. |
| `buildkit.feeds.v1.picture` | `System.Func<Component, int, int, Texture>` | Receive the viewer component, page and slot. Return a local texture or null. Retire the previous capture when the requested slot is empty. |
| `buildkit.feeds.v1.caption` | `System.Func<int, int, string>` | Return plain text for the page and slot. A leading `#` marks a generated camera ID. |
| `buildkit.feeds.v1.close` | `System.Action<Component>` | Release the viewer's captures when the tablet is lowered, hidden or loses its last feed. |

Pages start at zero. The tablet requests slots 0 and 1 even on a final page with only one camera. Keep the same ordering for pictures and captions. Check current ownership on each lookup and broadcast state before returning a texture. Clear the previous image on a page change or loss of access.

Circuit identifies cameras by object UUID and displays the Wire label or a short ID. Two cameras can share a label. An owned camera with broadcasting turned off can still appear in the list as offline. The client feed provider works independently of the server-side door adapter.

## Keys

Access traces the equipped player's aim on the host. Circuit publishes `buildkit.circuit.v1.keys` as `System.Func<GameObject, Connection, bool, int>` in the host script globals. The arguments are the hit object, caller and requested locked state. A result of 1 confirms success, -1 denies the action, 2 means the caller may use the lock and it is already as asked, and only 0 allows native resolution. Bare unowned map doors do not grant Keys permission. An owned native door must be closed and unlinked.

## Native map doors

[AccessMappedDoor](Assets/access/Shared/AccessMappedDoor.csx) walks from the collider hit to a single active, usable `Sandbox.Mapping.Door`. The door must be closed, locked and free of links in either direction. The Lockpick works on these doors. The Hackpad requires a fitted electronic target.

**The Lockpick admits only the local host for an unclaimed map door.** For guests or a dedicated server, derive from `AccessMapApi` in the consuming server, override the methods below and set `AccessMapPolicy.State().Host`. The object survives a script reload. The `Supported`, `Allowed` and `Act` delegate properties still work and take priority over `Host` while any of them is set, but a reload can drop them. Keep an unavailable policy's managed doors claimed and deny the action until the policy recovers.

| Method | Contract |
|---|---|
| `Supported(GameObject root)` | Return true for a door your game manages. The root here is the individual door leaf. |
| `Allowed(GameObject root, Connection caller, string action)` | Check the authenticated caller against current game rules. The Lockpick requests `"unlock"`. Keys can request `"lock"` or `"unlock"`. The host calls this at admission and completion. |
| `Act(GameObject root, Connection caller, string action)` | Apply the requested lock state to that exact leaf. The host checks that the component survived and reached the requested state. |

A claim requires both permission and execution callbacks. A rejected or ineffective action stays failed. The host still checks ownership on the hit and the leaf hierarchy.

## Fitted locks

Derive from `AccessDoorApi`, override the five methods below and call `AccessDoorBridge.Install(provider)` once per provider change. The object survives a script reload. `Install(resolve, locked, allowed, unlock, stamp)` with delegates still works, but a reload can drop them. The [Access server](Assets/access/Server/Access.server.csx) keeps one provider. Every install increments the revision and invalidates existing holds. See [the Circuit binding](README.md#access-with-circuit) for a complete call.

| Method | Return value |
|---|---|
| `resolve(GameObject hit)` | The active lock component on the intended device, or null for an unrelated hit. When a fitting and a map door share the exact leaf, the fitting determines the required weapon. Both permission checks apply. A fitting on a different leaf is rejected. |
| `locked(GameObject root, bool electronic)` | Whether this hardware is locked and matches the weapon. False for the weapon argument means Lockpick, true means Hackpad. |
| `allowed(GameObject root, GameObject actor, bool electronic)` | Current permission for the player object. Keep this check free of side effects. |
| `unlock(GameObject root, GameObject actor, bool electronic)` | Recheck the live game rule, perform the unlock and report success. Access relies on this result for fitted locks. |
| `stamp(GameObject root)` | A stable nonempty string covering hardware and claim identity. Change it when either changes. |

The fitted root is the resolved component's game object. Changing the actor, weapon, component, ownership, claim or stamp interrupts progress. A gap over 0.4 seconds expires the attempt. The host traces up to 96 units throughout the hold. The minimum durations are three seconds for the Lockpick and five for the Hackpad.

## Consumer checks

1. Use a closed mechanical door and repeat with a linked leaf. Only the single eligible door should unlock.
2. Grant a guest access through the game policy. Revoke it before completion and verify that the door stays locked.
3. Replace fitted hardware mid-hold, then release and press again. The replacement requires a full new hold.
4. Switch weapons, break line of sight or release primary. Check that no delayed unlock occurs.
5. Return success from a test map handler without changing the lock. Confirm that Access reports failure.
6. Start and release a temporary item restriction during a hold. Verify that the old attempt cannot complete and a fresh press works when allowed.
7. Give three cameras the same label. Cycle to the second page and confirm the spare slot clears. Disable the remaining feed, then lower the tablet and verify the viewer releases its captures.
