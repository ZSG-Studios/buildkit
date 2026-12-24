# Safeguard changelog

## Unreleased

- This addon now needs [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806). It no longer loads in normal Sandbox.
- Other players can no longer physgun, remove, break, set alight, wire, unwire or duplicate your build, even with Sandbox's Prop Protection off. The host and admins are exempt. (not yet checked with a second player)
- Server owners can stop Access's Lockpick and Hackpad from opening other players' locks with `extender_set "safeguard.picking 0"`. (not yet checked in game)
- Server owners can save the server rules with `extender_set`, so they stay after restarts and map changes.
- Fixed: a prop you had welded or roped could not be shared with other players.
- Fixed: the menu buttons and prop protection keep working after another addon loads.
- When the collision guard freezes several of your props at once, one message says how many instead of one for each. (not yet checked in game)
- Game makers: a permission check that fails with an error is now logged once; it still refuses.
- A ground pickup is no longer removed when its expiry record fails or was lost.
- Game makers: hooks can be installed as objects. The delegate forms still work.
- New collision spam guard switch in the server settings, off by default.

## Current Workshop build

- Hooks installed by a game can now be objects. The delegate forms still work.
- A ground pickup is no longer removed when its expiry record fails or was lost.

- Sharing now offers a separate Keypad permission. Grant it for one eligible build or across trusted builds so another player can use quick entry without learning your PIN.

- Games can hide Sharing, Server or both in Utilities. The host rejects requests for unavailable controls and omits their data from replies. Existing grants keep their original expiry.
- The Sandbox host now reads each active physgun’s grab and pull targets directly each physics step. This removes the scan of every tracked prop against every active physgun.
- Added coverage for nested restrictions, stale controls and direct requests to disabled sections.

## 2026-12-21 · First Workshop release

- Added scene-based ownership checks and expiring axis-lock and collision grants for individual props or trusted builders.
- Added Utilities controls for player sharing, revocation and admin-only server rules.
- Added ghost rendering, collision rules, fixture protection and pickup handling with configurable `safeguard_*` tags.
- Added an optional Buildkit tool adapter and separate compiled APIs for games that integrate Safeguard directly.

See the [architecture guide](Docs/Architecture.md) for module boundaries and integration examples.
