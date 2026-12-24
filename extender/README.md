# Sandbox Extender

ZSG Studios · Buildkit. Sandbox with small patches, plus compiled code that addons can call. It loads only addons published
for it (`ParentPackage` `zsg.sandbox_extender`; for the project in this folder, `local.sandbox_extender`). Sandbox Workshop
addons stay with Sandbox. What addons can call: [API.md](API.md). What changed: [CHANGELOG.md](CHANGELOG.md).

On the Steam Workshop: [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806) and
[DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3862505330).

Sandbox is (c) Facepunch, MIT (`LICENSE.sandbox`). It is not stored here. After cloning, or after an engine update:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File extender/Update-Sandbox.ps1
```

Sandbox is used as a module: none of it is tracked here. `SandboxBase.txt` locks it (repository, path, commit, tree and a
checksum), and this fetches it once, to `SandboxBase/<commit>` beside the repository:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File extender/New-SandboxSnapshot.ps1
```

The code comes from `Facepunch/sbox-public` on GitHub; the pictures, fonts and compiled assets git does not hold come from
Facepunch's artifact server, about 630 MB. The scripts here use that folder unless `-Engine` names another, and stop if
it is missing or does not match the lock. To move to a newer Sandbox, change the lock, check the patches and compile on
both engines. Players run Steam's engine, so the
result must compile there too: `0012-steam-chat-mute` is what that takes today.

`Update-Sandbox.ps1` is the only thing that builds the patched Sandbox. `-Source <folder>` reads another Sandbox than the
engine's, such as Steam's (never written to); `-Target <folder>` builds into an empty folder for a host game, as real
files: Sandbox, the patches, `Code/Api`, `Code/Extender` and the voice adapter. The patches refuse a Sandbox file that
differs from the one they were written for.

A fresh clone does not compile until `Code/CircuitVoice` links to Circuit's voice adapter
(`circuit/Assets/Code/Voice`). `Update-Sandbox.ps1` makes that link; `Link-Addons.ps1` makes it too.

| Path | What |
|---|---|
| `Code/Api/` | Public API for addon scripts |
| `Code/Extender/` | Game code of our own, speech first |
| `Code/CircuitVoice/` | Link to `circuit/Assets/Code/Voice`, which is game code. Circuit owns it |
| `Tests/` | Tests, run as addon scripts |
| Everything else under `Code/`, `Editor/`, `Assets/`, `Localization/`, `ProjectSettings/` | Copied Sandbox. Never edit by hand: see Patches below |
| `presentation/` | Our `description.md`; `Update-Sandbox.ps1` adds our pictures from `Docs/Icons/Extender` |

## Patches to Sandbox

A copied file changes only through `Patches/NNNN-name.patch`, applied in name order; several patches may change one
file. `Update-Sandbox.ps1` applies them, and stops before touching anything if Sandbox's own file has changed or a patch
no longer applies.

To add one: run `Update-Sandbox.ps1` (or `Patch-Sandbox.ps1`), edit the copied files, keeping the change small and the
real code in `Code/Extender`, then:

```powershell
.\extender\New-SandboxPatch.ps1 -Name spawn-filter -Why "Lets addons hide spawn entries." -Files Code/A.cs,Code/B.razor
```

Commit the patch, not the copied files (git ignores them). `Patch-Sandbox.ps1` rebuilds patched files from Sandbox's, so
an edit that is in no patch is lost the next time it runs. With no addon asking, a patched screen or action must behave
as Sandbox's does.

| Patch | What |
|---|---|
| `0001-workshop-both-sources` | The Workshop tabs list the Extender's own dupes and saves beside Sandbox's. Popular and Trending merge the two lists by score, so their order is close to Steam's but not exact |
| `0006-spawn-filter-tools` | A tool a `SpawnFilter` rule refuses cannot be chosen |
| `0007-spawn-filter-menus` | The menus hide refused entries and show `MenuPages` pages |
| `0002-object-access` | Object grants, and the delete, break, ignite and physgun rules |
| `0008-restyle-inspector` | The restyle rule and the inspector-change event |
| `0009-inspector-rules` | Object grants and rules for axis lock and collisions, and the breakable rule |
| `0010-spawn-filter-placement` | Tool gun placements ask `SpawnFilter`; the `sandbox.toolswitch` rule |
| `0011-spawn-menu-tabs` | A tab a `SpawnFilter` rule refuses is not made; a tab that cannot be made is left out and the others stay |
| `0012-steam-chat-mute` | Leaves out the chat-mute sign, which Steam's engine cannot ask for. Goes once Steam has the call |
| `0013-one-driver` | `HostOptions.OneDriverPerContraption`, off by default |
| `0014-drive-and-dupe-route` | the host tells `SpawnFilter` the route a dupe came by; `sandbox.drive.start` rules before driving a prop |
| `0003-lobby-choice` | `HostLobby` changes may close the lobby further |
| `0004-wiring-rules` | The `sandbox.wire` and `sandbox.unwire` rules |
| `0005-copy-rules` | The `sandbox.copy` rule |

## Before any publish

`Link-Addons.ps1` puts the Buildkit addons and tests into `Assets/`: with `-Copy` as copies of the last commit, so this
editor can be open next to Play, or without it as links, for one open editor at a time. `.gitignore` does not stop a
publish from uploading them (not tested). Publish from the copy `tools/New-ExtenderRelease.ps1` builds, which leaves both
out, and read the publish file list before uploading.

`Code/CircuitVoice` is the exception: it is game code, so the copy must hold its source as ordinary files, and the
publish file list must include them.

To see the Extender as players get it, for example to compare it with Sandbox, run `Link-Addons.ps1 -CodeOnly`:
it takes the addons and tests out again.
