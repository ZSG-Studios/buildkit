# Sign

A toolgun tool for placing text screens. Open it with **Q → Tools → Tools → Sign**.

**Needs the [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806). It does not run in normal Sandbox.**

Workshop: [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3862537669) · [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3862526763) (runs in the [DEV Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862505330)) · [Buildkit Collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535585) · [DEV collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535472). Use one edition at a time.

## Controls

| Input | Action |
|---|---|
| Primary | Place a screen on the aimed surface. On a prop (or anything with physics) the screen is welded to it |
| Secondary | Write the current settings onto the screen you aim at |
| Reload | Copy the aimed screen's settings into the tool |

A preview of the text follows your aim. It is tinted red on something you may not use, or when no line has text. Undo removes the screen.

## Settings

Up to eight lines. Each line has its text, size, colour, font (Poppins, Inter, Roboto or Roboto Mono), bold, italic, outline and its colour, shadow, alignment and an effect: none, rainbow, pulse or scroll. Add, remove and reorder lines at the top of the panel.

The screen has a background panel (colour, opacity, padding, border), can be two sided or face the viewer, and has a scale and a view distance.

## Placeholders

Each client fills these in: `{players}`, `{maxplayers}`, `{time}` (the host's clock), `{owner}`, `{server}`, `{map}` and `{number}`.

## Web text

A screen has a web address field, and `{web}` shows the first 32 characters from that address, refreshed every minute. Only the host fetches it. The server owner allows the site with `extender_web_allow "sign example.com"`. Only the host's screens with an address the host chose fetch, unless the owner types `extender_set "sign.web_anyone 1"` (needed on a dedicated server, where no player is the host). Then players choose the path on an allowed site, and redirects are not checked against the list. The address is visible to every player, so put no keys or passwords in it. Without the Extender there is no address field and `{web}` shows as typed.

## Wiring

A screen has three signal inputs for Sandbox's wiring: **Shown** (on/off), **Number** (the value of `{number}`) and **Show or hide** (flips it each time the signal turns on). Circuit's Wire tool does not target them.

## Drawing

On each client at most 96 screens are drawn, nearest first, and at most 24 animated screens move per frame; with more, they take turns.

## Copying

A screen keeps its text and settings in its own properties, which copies and saves carry. A pasted or loaded screen follows the server's limits: past the screen limit (or with Sign turned off) it is removed, and long lines and large sizes are cut. Pasted without the prop it was welded to, it stays frozen where it lands.

## Server limits

By default a player may own 40 screens, a line holds 128 characters (192 once placeholders are filled in) and a player may send 5 place or update actions a second. Text size, scale and view distance above the maximums (64, 8 and 5000) are lowered, and a screen wider than 600 or taller than 400 world units is shrunk to fit. The host checks that a new screen really is on the surface you aimed at, and refused actions say why. A host game's scripts can change the limits, add their own permission rule or turn Sign off. See [Docs/Architecture.md](Docs/Architecture.md).

## Not checked in game

What a second player sees, a real hand on the mouse, a dedicated server, the web text's refresh after a minute, and `{map}` (it showed a number in the test editor).
