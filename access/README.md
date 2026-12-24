# Buildkit Access

**Needs the [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806). It no longer loads in normal Sandbox.**

Find **Keys**, the **Lockpick**, **Hackpad** and **Camera Tablet** under **Weapon → Utility**. Equip them from your inventory. The server can restrict which items you can pick up, equip or use.

[Steam Workshop release](https://steamcommunity.com/sharedfiles/filedetails/?id=3860442624) · [DEV build](https://steamcommunity.com/sharedfiles/filedetails/?id=3860469667)

[Recent changes](CHANGELOG.md) · [Access API](Api.md)

## Keys

Equip **Keys**, aim at a closed door within 96 units and **left-click to lock** or **right-click to unlock**. Use the handle to move the door.

You can use Keys on your own native doors and on your Circuit fittings. On a public map door, install a fitting first. For native double doors linked to each other, one Circuit fitting lets you turn the lock from either leaf. Both leaves need to be closed to lock them. Its installer controls the lock, and other players can still use the unlocked door. Games can apply their own door permissions.

## Lockpick and Hackpad

Equip a door tool from your inventory, aim directly at a locked door and hold primary fire. Stay within 96 units and keep the same target in sight.

| Weapon | Compatible lock | Hold time |
| --- | --- | --- |
| Lockpick | Mechanical lock on a supported map door or compatible fitted door | 3 seconds |
| Hackpad | Electronic lock exposed by a compatible door addon | 5 seconds |

Both devices display a progress bar and percentage from host updates. The Hackpad also shows a moving scan line and charge strip on its screen. Its tones rise at each quarter and signal success or denial.

Release primary fire, press Reload or switch weapons to cancel. Start again with a fresh press. The host checks the equipped weapon, target, permissions and elapsed time. A successful attempt unlocks the door. Use the door normally to open it.

## Camera Tablet

The **Camera Tablet** stays on standby in your hand. Hold left-click to raise it and view your own cameras without wiring a Screen. Each page shows up to two cameras. Once the tablet is fully raised, press right-click to advance one page. The last page wraps to the first. Release left-click to stop viewing immediately and lower the tablet.

With Circuit connected, give cameras labels like **North gate** and **Loading dock** in Wire settings so you can tell the views apart. An unnamed camera shows the first eight characters of its UUID. If a camera shows **Offline**, check whether its **Off** input is active. If the list is empty, check that Circuit or another camera provider is running and that you own an available camera. The Lockpick and Hackpad work independently of the viewer.

## Installation

Enable either Release or DEV per session. Use the same edition on the host and clients. For a source install, mount `access.sbproj` under `<organisation>.sandbox_extender`. Keep the scripts, language file, models and weapon prefabs together. Access does not require Circuit, Blueprint, Stack or Align.

The inventory prefabs are `access/weapons/keys.prefab`, `access/weapons/lockpick.prefab`, `access/weapons/hackpad.prefab` and `access/weapons/tablet.prefab`. Use the game's normal weapon pickup or distribution rules. None requires the toolgun.

See the [Access API](Api.md) for guest authorization, fitted lock callbacks and interruption checks. The standalone Lockpick requires the local host for unclaimed native map doors.

## Door support

Access handles compatible mechanical map doors directly. A map door alone provides no electronic target for the Hackpad. Fitted locks require a compatible provider, such as Circuit with its optional door integration. Installing Access alone does not install door hardware or change a game's access policy.

If an attempt stops, check the lock type, distance and line of sight. A changed target, interrupted hold, missing provider or denied permission prevents completion. If the game changes its Access item restrictions during a hold, release primary fire and press again to start a new attempt.

### Access alone

For native Sandbox map doors, Access needs nothing else. A game that manages its own map doors can derive from `AccessMapApi` and set `AccessMapPolicy.State().Host`. Override `Supported(root)` to identify the doors the game manages, `Allowed(root, caller, action)` to check permission and `Act(root, caller, action)` to perform the approved action. For managed doors, override all three and restrict the action to `"unlock"`.

### Access with Circuit

In Sandbox Extender the two connect by themselves: the Lockpick works Circuit's fitted key locks and the Hackpad its keypad and smart locks. The host decides, with the same permission checks as for any other use of the lock, and doors a game manages through `CircuitDoorApi.Hooks()` follow those hooks. Without Circuit, Access behaves as on its own. Neither addon requires the other. A game that installs its own provider with `AccessDoorBridge.Install` or its own `AccessMapApi` keeps it.

The two halves are Access's `AccessCircuitDoors.server.csx` and Circuit's `CircuitDoorService.server.csx`, which publishes `buildkit.circuit.v1.door.*` in the host script globals. Keys, the Lockpick and the Hackpad have been used this way in a game by the host and by a second player.

A game that wants to connect them itself can start from the example server script `play/Assets/Server/BuildkitAccessBridge.server.csx` in the Buildkit repository. Keep it in the consuming game, as it names both addons, and omit it if either is absent.

## Other players' locks

The Lockpick and Hackpad also open a lock another player fitted to their own door, and that player is told. Keys, fitting, settings and removal stay with the owner. A door locked by hand, with Keys or with Wire stays unlocked after a pick or hack until somebody locks it; a lock that locked itself, as fitted or after its unlock time, does so again. With Safeguard installed this is allowed too, until the server sets `extender_set "safeguard.picking 0"`. Sandbox's Prop Protection, when a server turns it on, refuses it. Map doors are unchanged.

## Verification

From the standalone repository or the Buildkit root, run `pwsh -NoProfile -File tools/Test-AccessEdges.ps1`. It checks repeated inputs, expired holds, stale replies, progress values, feedback cues and prefab bindings. It uses test doubles for UI and time.

From the Buildkit root, run `./tools/Test.ps1 -Only access` in the shared Play project. For a live check, cancel a hold, switch weapons and retry on a fresh target. Confirm that both bars clear, the Hackpad screen follows progress and one completed hold produces one unlock. Check the fitted door adapter separately with Circuit mounted.
