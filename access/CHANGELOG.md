# Access changelog

## Unreleased

- This addon now needs [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806). It no longer loads in normal Sandbox.
- The Lockpick and Hackpad now also open a lock another player fitted to their own door, and that player is told. Keys and lock settings stay with the owner. (not yet checked in game)
- Keys now says "Already locked" or "Already unlocked" instead of "Access denied". (not yet checked in game)
- Fixed: a second player could be refused with "Access denied" when using Keys, the Lockpick or the Hackpad on their own lock.
- The Lockpick and Hackpad now work Circuit's fitted locks with both addons enabled.
- The Lockpick is now held like the Keys, with the pick pointing forward.
- Fixed: seen from outside, the Lockpick floated above the hand.
- Fixed: the items now show in your hand in the Sandbox Extender.
- Fixed: the Keys could float in an open hand instead of being held. (not yet checked in game)
- The Camera Tablet no longer stops with script errors after another addon loads a part, and its feeds come back. (not yet checked in game)
- The Camera Tablet's title and hint bars no longer cover the camera feeds.
- Game makers: hooks can be installed as objects. The delegate forms still work.

## Current Workshop build

- Hooks installed by a game can now be objects. The delegate forms still work.

- Equip **Keys** to lock an authorized door with primary fire or unlock it with secondary fire.

- A fitted map door now uses the matching Lockpick or Hackpad. Access checks both the door and its fitting before unlocking.

- Added the **Camera Tablet** under **Weapon → Utility**. Hold primary fire to view up to two cameras at a time. Press secondary fire to change pages and release primary fire to return to standby.
- Added an optional [client camera provider](Api.md#camera-feeds). Circuit supplies the local player's cameras with Wire labels or short IDs. A wired Screen is optional.
- Added [game item exclusions](Api.md#game-item-exclusions) for the Lockpick, Hackpad and Camera Tablet. Games can restrict individual items for the script lifetime or a temporary scope without deleting inventory entries.
- The host now checks item restrictions during Lockpick and Hackpad attempts and again before unlocking. Changing the item policy interrupts a hold, even if the restriction ends before the next update.
