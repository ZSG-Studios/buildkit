# Safeguard changelog

## Current Workshop build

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
