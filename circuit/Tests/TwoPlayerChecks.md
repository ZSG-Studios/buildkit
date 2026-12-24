# Two-player checks: live Wire Configure, range guides, door handles

Status: **planned, not run.** `tools/Test.ps1` refuses to run with more than one connection
(`tools/RunTests.cs`), so these are manual checks. The behaviour below is read from the source
and is what the run must confirm.

## Setup

- Buildkit Play on the master build, editor owned by Engineering. Agree a time first; nothing else
  may run tests while play is on.
- Start play (host, player **H**), then add one local second instance from the editor (player **G**).
  Do not join any external server. Confirm the exact menu entry on the first run and record it here.
- Never touch another project's editor. Keep both windows small and stop play when done.
- For each step record: who acted, what **both** screens showed, pass or fail, and a screenshot on failure.
  Watch both consoles; any Buildkit warning or error is a failure.

## A. Live Wire Configure

Code: `CircuitWireTool.Configure` / `ConfigureOnHost`, `CircuitWireSettings`.

| # | Steps | Expect |
|---|---|---|
| A1 | G places a Lamp, opens Wire Configure, changes Colour, then Radius | Sheet shows updating, then updated. Both screens show the new light. |
| A2 | Repeat on a G-owned Ranger (Range), Screen (TextSize) and Constant (Value, Message) | Values stick on both screens; reopening the sheet as G shows them. |
| A3 | H picks a G-owned device; G picks an H-owned device | Refused (owner only). No change on either screen. |
| A4 | G keeps the sheet open while H removes G's device with admin or undo | Sheet reports stale or closes. No error. |
| A5 | G edits, then switches weapon or walks past 1024 units before the reply | Refused or stale, never applied late. Sheet recovers within 5 s. |
| A6 | G drags a slider quickly for several seconds | Final value matches on both; no stuck "updating"; edit charges are sane. |
| A7 | H and G each edit their own device at the same moment | Each gets only their own reply. |

## B. Range guides

Code: `Client/CircuitRangeGuide.csx`. A local overlay, drawn for the aimed, pinned or configured
device while the Wire tool is out.

| # | Steps | Expect |
|---|---|---|
| B1 | G holds Wire and aims at each of: Ranger, Forcer, Weld latch (lines); Target finder, Magnet, Data socket, Lamp (spheres) | Guide matches the configured reach. Data socket has the second, double sphere. |
| B2 | H looks on while G aims | H sees nothing of G's guide. |
| B3 | H changes the range of an H-owned device; G aims at it | G's guide shows the new value. |
| B4 | Same devices placed **before** G joins | G's guide shows the current value, not the default. |
| B5 | Drive `Range` (Ranger, Magnet) and `Length` (Forcer) by wire, then G aims | **Suspected fail.** `Reach` reads the input value, which may exist only on the host, so G may see the typed setting. Compare with H. |
| B6 | Host limits lower than the setting (`MaxRange`, `FinderMaxRange`) | **Suspected fail.** `Reach` caps with limits read on the drawing machine. Compare G with H. |
| B7 | G pins one device, aims at another, then puts Wire away | Two guides, then none. |

## C. Door handles

Code: `CircuitDoorMount`, `CircuitDoorInstaller`; behaviour from `circuit/README.md`, Door.

| # | Steps | Expect |
|---|---|---|
| C1 | G fits each lock type to a spawned stock door and to a bare map door | Matching handles on both faces, seated the same on H and G, lever pointing inward. |
| C2 | H fits a lock, then G joins | G sees both handles in place with the right finish. |
| C3 | Unlocked door: each player opens and closes from both sides | Works for both; handles move with the leaf on both screens. |
| C4 | The non-installer tries to configure, wire and remove the fitting | All refused. |
| C5 | Key lock, Keypad and Smart lock used by the installer, then the other player | Only allowed players unlock. PIN never appears on the other screen. |
| C6 | Installer grants Keypad access in Safeguard sharing, then revokes it | Other player gets, then loses, quick entry. |
| C7 | Double map door: fit one leaf, lock with Keys from either leaf | Both leaves behave as one on both screens. |
| C8 | Installer undoes, or removes with Remover on a map door | Handles vanish on both screens; the map door stays and unlocks. |
| C9 | G installs, then disconnects | Fitting comes off on H; door is left unlocked. |
