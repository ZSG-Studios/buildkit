# Buildkit code rules

These follow the DarkRP Next rules, so the addons drop into it cleanly. `tools/Check.ps1` enforces the ones marked ✔.

## Sandbox stays unedited
Buildkit extends Sandbox only through its public surface: `ToolMode`, `IToolActionEvents`, the Signals attributes, `DuplicationData`, undo, `Ownable`/`HasAccess`, `ICustomSettingsSheet`, `Notices` and the Theme. If something can't be done that way, write it down as an open item. Never copy or patch a Sandbox file.

## Layout
- ✔ Each addon is an addon project whose parent is `facepunch.sandbox`, with no `Code/` folder.
- ✔ Scripts live in `Assets/<addon>/Shared/`, `Server/` or `Client/`:
  - **Shared**: components and tools that exist on every machine (anything with `[Sync]`, `[Rpc]` or `[Property]`).
  - **Server**: `*.server.csx` only. Rules, limits and every action that changes the world. These files run only on the host and are never sent to clients.
  - **Client**: presentation only (panels, sheets, HUD pieces).
- Shared code reaches the host side through one interface per addon (`I<Prefix>Host`, published on `<Prefix>Host.Current` by the server script). Shared code never names a server type, because clients don't have those files.
- One concept per file. The file name is the type name.

## The host decides
- Every action goes owner → `[Rpc.Host( NetFlags.OwnerOnly )]` → `FireToolAction()` → `CanTarget()` → `<Prefix>Host.Current` → act → `SetOwner`, `Track`, `AddUndoObject` → `FirePostToolAction()`.
- Never trust a value from the client. Clamp it, check it, or recompute it on the host.
- A refusal is a reason code (a phrase key such as `stack.refuse.limit`), sent with `<Prefix>Refuse.Send`. The player sees one short line.
- Limits and permissions come from `<Prefix>Policy` on the host. Defaults are permissive in Sandbox, and DarkRP Next replaces them.

## Names
- ✔ Every top-level type starts with the addon prefix: `Circuit`, `Blueprint`, `Stack`, `Align` (interfaces: `ICircuit…`).
- Console commands are lowercase: `circuit_*`, `blueprint_*`, `stack_*`, `align_*`. Saved preferences use `buildkit.<addon>.*`.
- ✔ Text the player sees is a phrase from `Assets/<addon>/<addon>.lang` (prefix `<addon>.`), written as `"#<addon>.key"`. English only for now.
- PascalCase types and members, camelCase private fields, `_camelCase` only where Sandbox's own pattern needs it.
- **Stable forever once released:** `[ClassName]`, component class names, `[Property]` names, port ids and phrase keys. Saves and blueprints depend on them.

## Shared look
- ✔ Anything shared between the addons is written once in `shared/*.tmpl` and stamped into each addon by `tools/Sync-Shared.ps1`. Never hand-edit a generated `<Prefix>Kit.csx`.
- See [Style.md](Style.md) for how the tools look and behave.

## Docs and commits
- Each addon keeps `README.md` (player guide), `Docs/Architecture.md` (public API: name, side, signature, example) and `CHANGELOG.md` up to date.
- Small commits, each one working. Run `tools/Check.ps1` before committing.
- "Done" means seen working in game, not just compiling.
