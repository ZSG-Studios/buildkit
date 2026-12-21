# Buildkit Access

Access adds two handheld weapons to Sandbox. Equip one from your inventory, aim directly at a locked door and hold primary fire. Stay within 96 units and keep the same target in sight.

| Weapon | Compatible lock | Hold time |
| --- | --- | --- |
| Lockpick | Mechanical lock on a supported map door or compatible fitted door | 3 seconds |
| Hackpad | Electronic lock exposed by a compatible door addon | 5 seconds |

Both devices display a progress bar and percentage from host updates. The Hackpad also shows a moving scan line and charge strip on its screen. Its tones rise at each quarter and signal success or denial.

Release primary fire, press Reload or switch weapons to cancel. Start again with a fresh press. The host checks the equipped weapon, target, permissions and elapsed time. A successful attempt unlocks the door. Use the door normally to open it.

## Installation

Enable either Release or DEV per session. Use the same edition on the host and clients. For a source install, mount `access.sbproj` under `facepunch.sandbox`. Keep the scripts, language file, models and weapon prefabs together. Access does not require Circuit, Blueprint, Stack or Align.

The two inventory prefabs are `access/weapons/lockpick.prefab` and `access/weapons/hackpad.prefab`. Use the game's normal weapon pickup or distribution rules. Neither weapon requires the toolgun.

See the [door API](Api.md) for guest authorization, fitted lock callbacks and interruption checks. Unclaimed native map doors accept only the local host.

## Door support

Access handles compatible mechanical map doors directly. A map door alone provides no electronic target for the Hackpad. Fitted locks require a compatible provider, such as Circuit with its optional door integration. Installing Access alone does not install door hardware or change a game's access policy.

If an attempt stops, check the lock type, distance and line of sight. A changed target, interrupted hold, missing provider or denied permission prevents completion.

### Access alone

For native Sandbox map doors, install Access without the Circuit bridge. A game that manages its own map doors can set three optional server callbacks on `AccessMapPolicy.State()`. Set `Supported(root)` to identify the doors the game manages, `Allowed(root, caller, action)` to check permission and `Act(root, caller, action)` to perform the approved action. For managed doors, supply all three and restrict the action to `"unlock"`.

### Access with Circuit

For games that mount both addons, the Buildkit repository provides the example server script `play/Assets/Server/BuildkitAccessBridge.server.csx`. Keep this script in the consuming game because it references both addons. Omit it if either addon is absent.

The script connects Circuit's fitted key locks to the Lockpick and keypad or smart locks to the Hackpad. Its startup call takes five callbacks in this order.

```csharp
AccessDoorBridge.Install( ( root ) => CircuitDoorExtension.Resolve( root ), ( root, electronic ) => CircuitDoorExtension.Locked( root, electronic ),
    ( root, actor, electronic ) => CircuitDoorExtension.Allowed( root, actor, electronic ), ( root, actor, electronic ) => CircuitDoorExtension.Unlock( root, actor, electronic ), ( root ) => CircuitDoorExtension.Stamp( root ) );
```

`Stamp(root)` returns null for an invalid target. Otherwise it identifies the hardware, motion component and game claim so the host can detect a change during a hold. The bridge also forwards map-door policy checks to the game's current `CircuitDoorApi.Hooks()`. Configure those game hooks for managed map doors so both addons use the same permissions.

## Verification

From the standalone repository or the Buildkit root, run `pwsh -NoProfile -File tools/Test-AccessEdges.ps1`. It checks repeated inputs, expired holds, stale replies, progress values, feedback cues and prefab bindings. It uses test doubles for UI and time.

From the Buildkit root, run `./tools/Test.ps1 -Only access` in the shared Play project. For a live check, cancel a hold, switch weapons and retry on a fresh target. Confirm that both bars clear, the Hackpad screen follows progress and one completed hold produces one unlock. Check the fitted door adapter separately with Circuit mounted.
