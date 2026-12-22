# Buildkit development

## s&box testing on GitHub master
Use the local Facepunch/sbox-public master build selected by the user-level `FACEPUNCH_ENGINE` for the client, dedicated server, editor, CLI and managed references. Refresh the shell variable from the user setting before tests and check that it points to the master checkout. Follow the local Codex engine path if an existing shell or Steam launch changed that setting. Do not fall back to Steam. Run the selected build’s `bin/managed/sbox-cli.exe --list`, match the exact worktree and project, and verify the process path and `editor_status` field `Paths.Engine` using `--connect <pid>`. Preserve existing sessions, coordinate any needed handover with the owner and avoid duplicate editors. Record the checkout commit with results.

## Main only

Work in the canonical Buildkit checkout on the local main branch. Use play/play.sbproj for all testing and play. One editor is shared by Circuit, Blueprint, Stack, Align, Access and Safeguard. Use tools/Open-Play.ps1 to verify every link and reuse the existing editor. Never start a second instance, launch a separate test project, test a snapshot, or run from another worktree. Preserve unsaved work and user sessions. Serialize engine checks.

Make changes directly on main. Keep each addon independently usable. Use only the authored Circuit models for component bodies and previews. Remove superseded features and fallback paths. A missing asset is a failed check. Verify the integrated result before reporting it as ready.

Use Docs/Plan.md and Docs/Rules.md. Keep Sandbox unchanged. Run tools/Check.ps1, relevant tools/Test.ps1 checks and scale tests for hot paths. Record interactive verification gaps separately. No external joins, live server launches, pushes or publishing without explicit user authorization.

Use one chat by default. When the user requests parallel work, coordinate exclusive paths and one editor owner. Report evidence and remaining blockers. Do not create schedules or automatically refill work.

## Game integration boundary

Whenever DarkRP or DarkRP Next comes up, expose or extend a reusable, documented Buildkit API and notify the DarkRP coordinator of the contract and validation needs. Keep every DarkRP-specific adapter, property rule, permission decision, map identifier, model mapping, UI and gameplay implementation in the DarkRP project. Buildkit must work independently in Sandbox with no DarkRP dependency. Do not import game code, register game-specific defaults or infer permission from a map hit.

Test the public contract in Buildkit with generic fixtures, including refusals and ordinary Sandbox behavior. The consuming project owns its integration and live map checks. Report those results separately. A missing or denied permission on a claimed target must never fall through to a less restrictive path.

## Buildkit chat directory

Use these existing chats when the user requests collaboration. A directory entry does not start work. Give each changed path to one owner, and keep one editor owner for all engine checks.

| Chat | Thread ID | Scope |
|---|---|---|
| Buildkit · Safeguard | `01a2996d-191b-7fe2-b768-11db2da0e7bb` | Addon setup, Play mounts, integration tests and validation |
| Buildkit · Safeguard API | `01a2996c-f953-7943-b0f3-f99af4ba18bd` | Host ownership, permission checks, sharing, revocation and compiled policy |
| Buildkit · Blueprint | `01a29091-f049-7d23-9477-19172dd246fe` | Copy, paste, library, placement and user controls |
| Buildkit · Blueprint API | `01a29973-00b6-7e80-bb51-7bbffb1b1bc0` | Public copy and paste contracts, format compatibility, host checks and consumer tests |
| Buildkit · Circuit | `01a29091-edd1-70a0-aa7e-4a0039ef18ff` | Devices, chips, wiring, placement and user controls |
| Buildkit · Circuit API | `01a29973-020c-7af2-b0fd-aac721fab71e` | Extension registration, settings, port compatibility, host checks and consumer tests |

Use `Buildkit | Safeguard` for the title, `safeguard` for the package, paths and phrase prefix, `Safeguard*` for Sandbox scripts and tests, and `Buildkit.Safeguard` for the compiled API. Access is the separate handheld door addon. Keep optional adapters in the consuming host. Verify the full affected target set at commit time, including after deferred work. Preserve stock Sandbox checks and independent addon loading.

## Requested removals and replacements

When the user asks to remove something, delete it from the implementation, including obsolete controls, handlers, styles, and references. When the user asks for a change, replace the old behavior and remove superseded code. Hiding, disabling, relabeling or leaving the old implementation behind does not count as removal. Verify the old behavior is gone in the source and, for UI, in the rendered tool. Preserve unrelated features and user data.

## Authorized Workshop releases

For a user-authorized release, use the installed s&box CLI tooling rather than automating the editor UI. `sbox-cli` has no direct publish flag in the current installation; inspect its current `--help` and `--skill sbox-cli` output, then use its editor bridge and the supported `Editor.ProjectPublisher` API only after verifying the available signatures. Run the publishing preview for each addon with explicit resource rules, inspect warnings and included files, and keep each addon separate.

Before uploading, resolve and verify the existing Workshop item ID for Align, Stack, Circuit and Blueprint. Preserve each item's current visibility, use its matching new Workshop image, and verify the returned item ID, URL and upload result. Never substitute a newly created item for an existing one or claim that a GitHub push updated Workshop. Record any compiler, authentication, network or upload refusal exactly. This release instruction does not grant standing permission for future pushes or uploads.

## Keep editors open
Reuse the matching running editor and hot reload changes, including major edits. Do not open duplicate editors or close them between checks, on handoff or for cleanup. Launch only when a live check is necessary, no matching session exists and the task permits it.
For s&box, run `sbox-cli --list`, match the exact project and worktree, then target its PID with `--connect <pid>`. Check `editor_status` for scene, unsaved changes and play state. Save code and wait for hotload to finish. Verify `LastCompileSucceeded`, inspect `compile_status` for errors and check the affected behavior as needed. Diagnose stale state with targeted refresh, tool rediscovery or reconnection first.
Restart only on explicit request or when a specific verified blocker requires it and the task authorizes it. Explain the reason first. Protect unsaved work and other sessions.
