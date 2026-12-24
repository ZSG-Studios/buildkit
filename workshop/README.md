# workshop: Buildkit's Workshop command line

A tool of its own: not part of any addon, the Extender or a release copy. Every command only shows unless `-Apply`
is given. It works on our own Workshop items, with Steam running and signed in to the account that owns them, and
reads the engine's folder from `FACEPUNCH_ENGINE`.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File workshop/Workshop.ps1 status
```

| Command | Shows, and with `-Apply` does |
|---|---|
| `status` | One line per item and channel: live against the repository. Never writes |
| `page` | Title, description, thumbnail, gallery and visibility, without uploading content |
| `update` | Builds the release copy, checks it, and with `-Apply -Note "..."` uploads its content through the editor's publisher. One `-Name`, one `-Channel` |
| `all` | `update` for every item in order (Extender first) on one `-Channel`, stopping at the first error |
| `restore` | Puts a saved page back: `-Name`, `-Channel`, `-Backup <folder>`, then `-Apply` |
| `subscribe` | Which of our items the Steam account is subscribed to; `-Apply` subscribes the missing ones |

Two more scripts stand beside it: [Descriptions.ps1 and Collections.ps1](#descriptions-only-and-the-collections).
The commands further down are written as `.\workshop\...`; in Windows PowerShell, allow scripts for the window first
with `Set-ExecutionPolicy -Scope Process Bypass`.

`-Name <item>` and `-Channel Release|Dev|Both` narrow it. `-Offline` checks the repository's side without Steam.
A command that fails or prints a `PROBLEM` line exits 1; `status` only counts problems and stays 0. `restore` refuses
a backup that is missing a picture it lists.

## Where things come from

| What | From |
|---|---|
| Items and numbers | `Items.ps1`, which reads `tools/ReleaseRules.ps1`; nothing else can be touched |
| Title | the project's `Title`, with `[DEV] ` on the DEV item |
| Description | the `text` block of "Page description" in `Docs/Workshop/<Page>.md`, "(release)" or "(DEV)" where it has them |
| Thumbnail | `workshop/pictures/<item>/[release\|dev/]thumbnail.png`, else `Docs/Icons/<Page>/Release.png` or `DEV.png` |
| Gallery | `workshop/pictures/<item>/[release\|dev/]gallery/`, ordered by file name |

A missing thumbnail or an empty gallery folder leaves what is live as it is.

## What `page -Apply` does

It writes `-Parts description,thumbnail,gallery` (add `title` to write the title) and `-Visibility` only when named.
Per item it asks you to type the item's name, saves the live page in `Exports/Workshop/backup`, then writes through
Steam's Workshop interface (ISteamUGC) with the signed-in Steam client. It uses no password, token or cookie.
It refuses: an item another account owns, a description over 7999 bytes or still holding `EXTENDER_LINK`, and a
picture of 1 MiB or more or not jpg, png or gif.

Show-only compares pictures by size; `-Apply` compares them byte for byte with the backup.

## Required items

Every `update` and page write adds the Extender of the channel to an addon's "Required items" on Steam
(`tools/ReleaseRules.ps1`), reads them back and fails if one is not there. Nothing is ever removed. A release addon is
refused while the release Extender has no number. Only the required item, on pages already live:

```powershell
.\workshop\Workshop.ps1 page -Name all -Channel Dev -Parts required -Apply
```

## Subscribing to our items

```powershell
.\workshop\Workshop.ps1 subscribe -Name all -Channel Dev
```

Shows which of our items (numbers from `tools/ReleaseRules.ps1` and `ids.json` only) the signed-in Steam account is
subscribed to. With `-Apply` it subscribes the missing ones and waits up to a minute for the downloads. It never
unsubscribes.

## Gallery pictures

A picture replaces the live one of the same name (a number or `DEV-` in front and the file type do not count) or is
added. Other live pictures stay; `-RemoveOthers` removes them, and the show output lists each one by name. `restore`
puts a saved gallery back exactly, so it lists what it removes without that switch.

`-Order` puts the live pictures in the order of our file names; a new picture is otherwise added at the end. Live
pictures without a file of ours follow them. Steam has no call that moves a picture, so each slot holding the wrong one
is replaced, all in one update. A picture whose size Steam does not tell is listed as WRITE; `-Apply` compares the bytes
and leaves it when it is already right. Without `-Apply` it lists the order it would write:

```powershell
.\workshop\Workshop.ps1 page -Name circuit -Channel Release -Parts gallery -Order
```

## Uploading content (`update`, `all`)

1. `update -Name <item> -Channel Dev` builds the release copy with `tools/New-AddonRelease.ps1` or
   `New-ExtenderRelease.ps1` and checks it: the right item, the Extender as parent, no Sandbox files
   (`tools/Check-SandboxAssets.ps1`), the page text and pictures. A copy with an editor open in it is not rebuilt.
2. Nothing to open: with `-Apply` the tool opens an editor on the copy without taking focus, one at a time, and closes
   the one it opened. An editor you already have open on the copy is used and left open. Copies are built only with
   `-Apply`.
3. `update -Name <item> -Channel Dev -Apply -Note "..."` (add `-New` for an item that does not exist yet). It asks
   you to type the item's name, saves the live page, and runs `Editor.ProjectPublisher` in that editor through
   `sbox-cli`, so compiling, metadata and tags are the engine's own. The copy must
   be of committed code. After the upload it writes the description and pictures on the Workshop item (a second
confirmation). A new item is unlisted unless `-Visibility public` is given.

Everything goes through the Steam client signed in on this PC; if it is not running or signed in, the command stops.
The tool has no login, key, password or token of its own.

A new item's number is read from the copy and saved in `ids.json` at once. Record it in `tools/ReleaseRules.ps1` too:
until then the next build of the copies is refused.

## What it cannot do

- Accept Steam's Workshop agreement.
- If Steam creates a new item and the upload then fails, the publisher gives no number. The next run refuses to make
  a second item with the same title; find the first one in your Workshop list and record its number.
- Add or remove videos on a page; they are left alone.

## Descriptions only, and the collections

```powershell
.\workshop\Descriptions.ps1 -Channel Dev -Apply
```

```powershell
.\workshop\Collections.ps1 -Channel Release -Apply
```

`Descriptions.ps1` writes the description of the Extender and the eight addons of one channel, leaves pages that
already match and reads each written one back. `Collections.ps1` keeps the two Buildkit collections (numbers in
`collections.json`): title, text, cover and our items in order. Both only show without `-Apply`; with it they ask
you to type one line before writing. The collections: [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535585) and [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3862535472).
