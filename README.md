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
tools/    Sync-Shared.ps1 (stamp shared/ into the addons), Check.ps1 (rule and compile checks)
Docs/     Rules.md (how code is written here), Style.md (how the tools look and behave)
<addon>/  <addon>.sbproj, Assets/<addon>/{Shared,Server,Client}/, Assets/<addon>/<addon>.lang, Docs/
```

## Working on it

Open an addon in the s&box editor (`sbox-cli --project <addon>`). Its test scene runs Sandbox with the addon loaded. After changing anything, run:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Check.ps1
```

If you edited `shared/`, run `tools/Sync-Shared.ps1` first and commit the template and the copies together.

## License

MIT, see [LICENSE](LICENSE). Credits for the projects that inspired these addons are in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
