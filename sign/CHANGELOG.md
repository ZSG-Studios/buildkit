# Sign changelog

## Unreleased

First version. It needs [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806) and does not load in normal Sandbox.

- The `sign` tool places screens with up to eight styled lines, a background panel and placeholders, and welds them to props.
- The host checks every placement against the surface and keeps limits on screens, text and size. Players and other screens are refused as targets.
- Scripts can add a permission rule, change the limits or turn the tool off.
- Screens have signal inputs for Sandbox's wiring.
- `{web}` shows text the host fetches from an address set on the screen.

Not yet checked in game: a second player's view, a dedicated server and the web text's refresh after a minute.
