# Access door API

Use the host to decide whether a held weapon can unlock a door. Access owns the timed attempt. A game provides the door policy and, for fitted hardware, a component adapter. Both live outside the client weapon code.

## Native map doors

[AccessMappedDoor](Assets/access/Shared/AccessMappedDoor.csx) walks from the collider hit to a single active, usable `Sandbox.Mapping.Door`. The door must be closed, locked and free of links in either direction. The Lockpick works on these doors. The Hackpad requires a fitted electronic target.

**An unclaimed map door admits only the local host.** For guests or a dedicated server, install the following callbacks on `AccessMapPolicy.State()` in the consuming server. Keep an unavailable policy's managed doors claimed and deny the action until the policy recovers.

| Callback | Contract |
|---|---|
| `Supported(GameObject root)` | Return true for a door your game manages. The root here is the individual door leaf. |
| `Allowed(GameObject root, Connection caller, string action)` | Accept only `"unlock"` and check the authenticated caller against current game rules. The host calls this at admission and completion. |
| `Act(GameObject root, Connection caller, string action)` | Unlock that exact leaf and return true on success. The host checks that the same component survived and is unlocked. |

A claim requires both permission and execution callbacks. A rejected or ineffective action stays failed. The host still checks ownership on the hit and the leaf hierarchy.

## Fitted locks

Call `AccessDoorBridge.Install(resolve, locked, allowed, unlock, stamp)` once per provider change. The [Access server](Assets/access/Server/Access.server.csx) keeps one set of delegates. Every install increments the revision and invalidates existing holds. See [the Circuit binding](README.md#access-with-circuit) for a complete call.

| Callback | Return value |
|---|---|
| `resolve(GameObject hit)` | The active lock component on the intended device, or null for an unrelated hit. A hit resolving to both a map door and a fitted lock is rejected. |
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
