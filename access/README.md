# Buildkit Access

Access adds two handheld weapons to Sandbox. Equip one from your inventory, aim directly at a locked door and hold primary fire. Stay within 96 units and keep the same target in sight.

| Weapon | Compatible lock | Hold time |
| --- | --- | --- |
| Lockpick | Mechanical lock on a supported map door or compatible fitted door | 3 seconds |
| Hackpad | Electronic lock exposed by a compatible door addon | 5 seconds |

Both devices show the percentage confirmed by the host. The Hackpad also shows a moving scan line and charge strip on its screen. Its tones rise at each quarter and signal success or denial.

Release primary fire, press Reload or switch weapons to cancel. Start again with a fresh press. The host checks the equipped weapon, target, permissions and elapsed time. A successful attempt unlocks the door. Use the door normally to open it.

## Installation

Mount `local.access` on the host and clients with `facepunch.sandbox` as the parent. Keep the scripts, language file, models and weapon prefabs together. Access does not require Circuit, Blueprint, Stack or Align.

The two inventory prefabs are `access/weapons/lockpick.prefab` and `access/weapons/hackpad.prefab`. Use the game's normal weapon pickup or distribution rules. Neither weapon requires the toolgun.

See the [door API](Api.md) for guest authorization, fitted lock callbacks and interruption checks. Unclaimed native map doors accept only the local host.

## Door support

Access handles compatible mechanical map doors directly. A map door alone provides no electronic target for the Hackpad. Fitted locks require a compatible provider, such as Circuit with its optional door integration. Installing Access alone does not install door hardware or change a game's access policy.

If an attempt stops, check the lock type, distance and line of sight. A changed target, interrupted hold, missing provider or denied permission prevents completion.

### Access alone

For native Sandbox map doors, install Access without the Circuit bridge. A game that manages its own map doors can set three optional server callbacks on `AccessMapPolicy.State()`. Set `Supported(root)` to identify the doors the game manages, `Allowed(root, caller, action)` to check permission and `Act(root, caller, action)` to perform the approved action. For managed doors, supply all three and restrict the action to `"unlock"`.

### Access with Circuit

When both addons are mounted, include the game-side server script `play/Assets/Server/BuildkitAccessBridge.server.csx`. Keep this script in the consuming game because it references both addons. Omit it if either addon is absent.

The script connects Circuit's fitted key locks to the Lockpick and keypad or smart locks to the Hackpad. Its startup call takes five callbacks in this order.

```csharp
AccessDoorBridge.Install( ( root ) => CircuitDoorExtension.Resolve( root ), ( root, electronic ) => CircuitDoorExtension.Locked( root, electronic ),
    ( root, actor, electronic ) => CircuitDoorExtension.Allowed( root, actor, electronic ), ( root, actor, electronic ) => CircuitDoorExtension.Unlock( root, actor, electronic ), ( root ) => CircuitDoorExtension.Stamp( root ) );
```

`Stamp(root)` returns null for an invalid target. Otherwise it identifies the hardware, motion component and game claim so the host can detect a change during a hold. The bridge also forwards map-door policy checks to the game's current `CircuitDoorApi.Hooks()`. Configure those game hooks for managed map doors so both addons use the same permissions.
