# Safeguard changelog

## 25 December 2026

- Removed: the Axis locks and Collisions choices under Sharing, which changed nothing in Sandbox. Game makers can still grant and check them.
- Corrected the tagged fixtures hint: they resist physgun grabs, and only tagged NPCs take no damage.

## 24 December 2026

- Runs in normal Sandbox again and needs nothing else.
- Gone with the Sandbox Extender: stopping damage and breaking of your props, saving rules with console commands, and the automatic collision guard.
- Other players can't physgun, tool or carry your build. On by default, with a Protect builds switch; the host and admins are exempt. (not yet checked with a second player)
- Server owners can stop Access's Lockpick and Hackpad from opening other players' locks with the Others can pick locks switch. (not yet checked in game)
- Rules the server owner changes in Utilities are saved and stay after restarts and map changes. (not yet checked in game)
- Fixed: a prop you had welded or roped could not be shared with other players.
- Fixed: the menu buttons and prop protection keep working after another addon loads.
- Game makers: a permission check that fails with an error is now logged once; it still refuses.
- A ground pickup is no longer removed when its expiry record fails or was lost.
- Game makers: hooks can be installed as objects. The delegate forms still work.

## Earlier Workshop build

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
