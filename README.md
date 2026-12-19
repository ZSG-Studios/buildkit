# Buildkit

Four building addons for s&box's Sandbox mode. They share one look and the same rules, and each one also works on its own.

| Addon | What it does | Folder |
|---|---|---|
| **Circuit** | Wire components together: gates, sensors, screens and controls, plus **Chip**, a scripting chip | [circuit/](circuit) |
| **Blueprint** | Copy, save, share and paste whole contraptions | [blueprint/](blueprint) |
| **Stack** | Place copies of a prop in a row, in any direction | [stack/](stack) |
| **Align** | Move, rotate and mirror props precisely using points, lines and planes | [align/](align) |

Each addon is an s&box **addon project** whose parent is `facepunch.sandbox`. Addons can't ship compiled code, so all logic is `.csx` scripts under `Assets/`. The addons extend Sandbox's own toolgun, signals, duplicator and undo. Sandbox itself is never edited.

## Layout

```
shared/   the single source of the shared look (Kit.csx.tmpl), stamped into every addon
tools/    Sync-Shared.ps1 (stamp shared/ into the addons), Check.ps1 (rule checks; -Compile compiles every addon in the harness editor)
harness/  empty Sandbox addon that the checks and tests open
Docs/     Rules.md (how code is written here), Style.md (how the tools look and behave)
<addon>/  <addon>.sbproj, Assets/<addon>/{Shared,Server,Client}/, Assets/<addon>/<addon>.lang, Docs/
```

## Working on it

To play with one addon, open it in the s&box editor (`sbox-cli --project <addon>`); its test scene runs Sandbox with the addon loaded.

All automated checks and tests run in one shared **harness** editor (`sbox-cli --project harness`), which mounts no addon and loads them on demand. Runs take turns through `harness/.lock`. After changing anything, run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Check.ps1 -Compile
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Test.ps1
```

- `Check.ps1`: layout, prefix and phrase rules; with `-Compile`, compiles every script with the engine's script compiler. `-Only stack,align` limits the compile.
- `Test.ps1`: play-mode tests from `<addon>/Tests/<Prefix>*Tests.csx`. `-Only` and `-Filter` narrow the run.

If you edited `shared/`, run `tools/Sync-Shared.ps1` first and commit the template and the copies together.

## License

MIT, see [LICENSE](LICENSE). Credits for the projects that inspired these addons are in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
