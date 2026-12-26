# Sign changelog

## 26 December 2026

- With Circuit installed, a screen is a Circuit part. Wire its text, number, colour, size, brightness and scroll speed, or show and hide it. Your own design comes back when you remove the wire.

## 24 December 2026

- Runs in normal Sandbox again and needs nothing else.
- Removed: `{web}` text, the web address setting and the console settings that allowed sites. A screen saved with `{web}` shows a dash there.

## Earlier Workshop build

First version. It needed Sandbox Extender.

- The `sign` tool places screens with up to eight styled lines, a background panel and placeholders, and welds them to props.
- The host checks every placement against the surface and keeps limits on screens, text and size. Players and other screens are refused as targets.
- Scripts can add a permission rule, change the limits or turn the tool off.
- Screens have signal inputs for Sandbox's wiring.
- `{web}` shows text the host fetches from an address set on the screen.

Not yet checked in game: a second player's view, a dedicated server and the web text's refresh after a minute.
