# Buildkit

Independent addons for s&box's Sandbox mode.

**New to scripting?** [Learn Expression Chip](circuit/Docs/LearnExpression.md) by wiring a button to a counter, editing it in place and controlling a light from chat. See the [language and function reference](circuit/Docs/Chip.md) for syntax and examples.

| Addon | What it does | Folder |
|---|---|---|
| **Circuit** | Connect sensors, controls, gates and displays. Combine signals or program an Expression chip. | [circuit/](circuit) |
| **Blueprint** | Copy, save, share and paste whole contraptions | [blueprint/](blueprint) |
| **Stack** | Place copies of a prop in a row, in any direction | [stack/](stack) |
| **Align** | Move, rotate and mirror props precisely using points, lines and planes | [align/](align) |
| **Access** | Lock and unlock doors with Keys, use a Lockpick or Hackpad on supported locks and view your cameras on a handheld tablet. | [access/](access) |
| **Safeguard** | Manage prop physics, ownership and limited sharing through a host API | [safeguard/](safeguard) |

## API guides and Workshop listings

Enable one channel per addon. [Kestrel](https://github.com/ZSG-Studios/kestrel-turret) is a separate project.

| Addon | Developer guide | Regular | Development |
|---|---|---|---|
| Access | [API](access/Api.md) | [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3860442624) | [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860469667) |
| Align | [API](align/Docs/Architecture.md) | [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3858907548) | [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860466968) |
| Blueprint | [API](blueprint/Docs/Architecture.md) | [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3858906846) | [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860467821) |
| Circuit | [API](circuit/Docs/Architecture.md) | [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3858906407) | [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860468182) |
| Turret Mount | [API](https://github.com/ZSG-Studios/kestrel-turret/blob/main/Api.md) | [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3860449104) | [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860470050) |
| Safeguard | [API](safeguard/Api.md) | [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3860503892) | [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860503645) |
| Stack | [API](stack/Docs/Architecture.md) | [Release](https://steamcommunity.com/sharedfiles/filedetails/?id=3858907174) | [DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3860469287) |

Each of the six addons runs independently on `facepunch.sandbox`. Circuit has its own tab. Blueprint, Stack and Align use Sandbox Tools. Access adds handheld items. Safeguard manages props on the host. Open **Utilities → Safeguard → Sharing** to manage grants. Server controls require admin permission.

Games can [restrict individual items and actions](Docs/GameItems.md) without changing the defaults for other hosts.

## Try the latest features

- **Control one light from two buttons.** In [Circuit](circuit/README.md), open **Wire → Advanced → Combine inputs** and select **Any**. Connect both buttons to the same **On** input. Either button can now switch the light on.
- **Check your cameras.** Enable matching editions of Circuit and [Access](access/README.md). Aim a camera when you place it and name it in Wire settings. Hold left-click on the Camera Tablet to view your feeds and right-click to turn the page. Release left-click to return to standby.

## Using Safeguard

Mount [Buildkit | Safeguard](safeguard/README.md) on the host. Sandbox runs the server scripts under `Assets/safeguard/Server`. A compiled game can instead link the C# sources under `safeguard/Assets/Code/Core` and import `Buildkit.Safeguard`. Keep those sources outside the addon resources.

[Prop physics](safeguard/Physics.md) operates independently of tool permissions. Temporary ghosting and Circuit’s Fading Door are separate features. The compiled physics implementation receives collision starts directly. To count collision spam in a script-only setup, a host adapter must report each collision start through `SafeguardPropSafety.RecordCollision()`.

Safeguard starts automatically when the scene begins updating. Its startup hooks create the host ledger and a local ghost view. Custom integrations can use `SafeguardHost.For( Scene )` on the host and `SafeguardGhostView.For( Scene )` locally to retrieve the scene instances.

Use the [permission API](safeguard/Api.md) from a host adapter for tools that need Safeguard checks. Keep the normal Sandbox checks, then check every affected target immediately before applying the change. Repeat the checks when queued work resumes. Players can delegate axis locks and collisions. Neither permission grants an edit, deletion or copy.

## Layout

- `shared/` contains templates for the four building tools and their tests. All six addons use the game item policy template. Safeguard also uses the shared test check helper.
- `tools/` contains the template generator, static checks and Play test runner.
- `play/` mounts the addon scripts and tests from main. Optional adapters live in the consuming host.
- `integration/Tests/` checks interactions between addons.
- [Rules](Docs/Rules.md) and [Style](Docs/Style.md) cover implementation and presentation.

## Working on it

Set `FACEPUNCH_ENGINE` to the `game` directory of your local Facepunch master build. Use `tools/Open-Play.ps1` to verify the links and reuse the existing Buildkit Play editor. Preserve manual sessions. Run automated checks only when the scene is available. The test runner uses `play/.lock` to serialize runs. Filters select tests while all six addons remain mounted.

Use one asset compiler for each physical addon folder. Two projects linked to the same files can repeatedly rebuild the same materials and cause temporary file-open errors. If this happens, check the project links and compiler logs. Wait for a quiet build and verify the affected materials before testing or publishing.

Check for enabled Workshop copies before testing. A Workshop version can add retired scripts even when main supplies the newer files. If a standalone Inspect tool appears alongside Wire, the session is loading an older copy of Circuit.

```powershell
pwsh -NoProfile -File tools/Check.ps1
pwsh -NoProfile -File safeguard/Tests/Test-Core.ps1
pwsh -NoProfile -File tools/Check.ps1 -Compile
pwsh -NoProfile -File tools/Test.ps1 -Only safeguard
pwsh -NoProfile -File tools/Test.ps1 -Only integration -Filter Safeguard
pwsh -NoProfile -File tools/Test.ps1
```

- `Check.ps1` checks layout, prefixes and phrases. `-Only stack,align` filters addon-specific static checks and report rows. With `-Compile`, diagnostics cover every script mounted in Play. Selecting Safeguard also checks for exactly one active host listener.
- `Test.ps1`: play-mode tests from `<addon>/Tests/<Prefix>*Tests.csx`. `-Only` and `-Filter` narrow the run.

If you edited `shared/`, run `tools/Sync-Shared.ps1` first and commit the template and the copies together.

### Deeper release checks

Run the offline checks before opening a test scene. The Access checks cover repeated inputs, progress boundaries and the first-person prefab. The Blueprint checks exercise the production budget and owner queue against a reference order.

```powershell
pwsh -NoProfile -File tools/Test-AccessEdges.ps1
pwsh -NoProfile -File tools/Test-BlueprintEdges.ps1
pwsh -NoProfile -File tools/Test-GameItems.ps1
pwsh -NoProfile -File safeguard/Tests/Test-Core.ps1
```

With Buildkit Play saved, idle and compiled, run these one at a time. The live checks exercise unlinking, ownership changes, partial rollback, permission revocation and changing targets. Allow each test scene to retire before starting the next run. Keep the separate 64-owner test first on a cold editor when measuring cold startup.

```powershell
pwsh -NoProfile -File tools/Test.ps1 -Crowd64
pwsh -NoProfile -File tools/Test-Edges.ps1
pwsh -NoProfile -File tools/Test.ps1 -Scale
```

Before publishing, export the actual Workshop preview file lists as `<root>/<DEV or Release>/<addon>/manifest.json` with one JSON array of `Name` and `Size` pairs. Run `pwsh -NoProfile -File tools/Test-WorkshopManifests.ps1 -Previews <root>`. Use `-Kestrel <path-to-circuit_turret>` to include its standalone manifests. This checks file membership and size parity. Validate guest mounts separately.

## License

MIT, see [LICENSE](LICENSE). Credits for the projects that inspired these addons are in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
