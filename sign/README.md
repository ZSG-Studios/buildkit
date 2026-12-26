# Sign

A toolgun tool for placing text screens. Open it with **Q → Tools → Tools → Sign**.

Runs in normal Sandbox and needs nothing else.

Workshop: [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3862537669) · [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3862526763) · [Buildkit Collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535585) · [DEV collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535472). Use one edition at a time.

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

Each client fills these in: `{players}`, `{maxplayers}`, `{time}` (the host's clock), `{owner}`, `{server}`, `{map}` and `{number}`. A screen saved with the removed `{web}` shows a dash there.

## Wiring

A screen has three signal inputs for Sandbox's wiring: **Shown** (on/off), **Number** (the value of `{number}`) and **Show or hide** (flips it each time the signal turns on). Sandbox's own link tool uses these.

With Circuit installed, a screen is also a Circuit part, so the **Wire** tool connects to it. The ports appear once the map holds another Circuit part. Place screens with the Sign tool, not from Circuit's list. (not yet checked in game)

| Port | What it does |
| --- | --- |
| Text | Replaces the lines. Each line of the text becomes a line on the screen, up to eight, in the style of your line at that place. |
| Number | The value of `{number}`. |
| Color | The text colour: red, green and blue from 0 to 255. |
| Shown | Shows the screen while on and hides it while off. |
| Toggle | Shows or hides the screen each time it turns on. A wired **Shown** wins. |
| Size | The size of the whole screen, 0.1 to 8. |
| Brightness | 0 is black, 1 is the full colour. |
| ScrollSpeed | How fast lines with the Scroll effect move, -4 to 4. 1 is normal, a negative number runs backwards. |

**Shown** and **Text** also come out. A wire never changes your design: remove it and your own text and settings are back. Saves and copies keep your own text. Wired text follows the same limits as typed text, and text that is too long is cut. While a Circuit wire is connected, it wins over Sandbox's own link.

First example: wire a Zone's **Players** into **Text** and the screen shows who is there.

## Drawing

On each client at most 96 screens are drawn, nearest first, and at most 24 animated screens move per frame; with more, they take turns.

## Copying

A screen keeps its text and settings in its own properties, which copies and saves carry. A pasted or loaded screen follows the server's limits: past the screen limit (or with Sign turned off) it is removed, and long lines and large sizes are cut. Pasted without the prop it was welded to, it stays frozen where it lands.

## Server limits

By default a player may own 40 screens, a line holds 128 characters (192 once placeholders are filled in) and a player may send 5 place or update actions a second. Text size, scale and view distance above the maximums (64, 8 and 5000) are lowered, and a screen wider than 600 or taller than 400 world units is shrunk to fit. The host checks that a new screen really is on the surface you aimed at, and refused actions say why. A host game's scripts can change the limits, add their own permission rule or turn Sign off. See [Docs/Architecture.md](Docs/Architecture.md).

## Not checked in game

What a second player sees, a real hand on the mouse, a dedicated server, and `{map}` (it showed a number in the test editor).
