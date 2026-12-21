# Access changelog

## Current Workshop build

- Added the **Camera Tablet** under **Weapon → Utility**. Hold primary fire to view up to two cameras at a time. Press secondary fire to change pages and release primary fire to return to standby.
- Added an optional [client camera provider](Api.md#camera-feeds). Circuit supplies the local player's cameras with Wire labels or short IDs. A wired Screen is optional.
- Added [game item exclusions](Api.md#game-item-exclusions) for the Lockpick, Hackpad and Camera Tablet. Games can restrict individual items for the script lifetime or a temporary scope without deleting inventory entries.
- The host now checks item restrictions during Lockpick and Hackpad attempts and again before unlocking. Changing the item policy interrupts a hold, even if the restriction ends before the next update.
