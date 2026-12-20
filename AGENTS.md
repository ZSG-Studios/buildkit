# Buildkit automated development

## Editor limit

Keep at most one s&box editor open for this project. Reuse its existing window and scene. Before opening an editor, check for an existing instance of this project; close older duplicate instances gracefully, allowing unsaved work to be saved, and then use the remaining editor. Do not launch another copy for parallel work.

## Standing test authorization

The user approved ongoing local Buildkit s&box tests, repeated 64-owner simulations and disposable test-scene restarts, including parallel editors. This replaces the previous engine testing hold. Coordinator assigns one owner per isolated editor. Only that owner may start, run or restart its disposable test scene. Verify distinct project identities, scratch roots, PID routing, locks, outputs and logs. Never open a second copy of the same project. Keep unsaved scenes and shared sessions untouched. Run independent suites concurrently, serialize only conflicting resources and measure strict performance without competing heavy loads. No remote joins, live server launches, pushes or publishing.

## Development scope


These instructions apply to the user-authorized eight-chat run only. They supersede prior staffing, dispatch, queue and scheduling instructions for this run. Follow later user changes immediately. Preserve explicit holds and project safeguards. Historical chats and old boards cannot start a run.

Use Docs/Plan.md and Docs/Rules.md. Keep Sandbox unedited and Circuit, Blueprint, Stack and Align independently usable. Coordinate shared harness use. Follow the required tools/Test.ps1 checks before acceptance. Use scale runs for relevant hot-path work. Record interactive gaps separately.

## Eight permanent chats

MAIN owns product direction, architecture and integration acceptance. Coordinator alone dispatches and records assignments. Engineering handles shared contracts and integration. Circuit owns wiring and signals. Blueprint owns capture, paste and undo. Stack and Align owns placement and transforms. QA independently verifies results. Daybreak is a read-only liaison. Use the current Coordinator workspace AGENTS.md for thread IDs and models.

## Parallel assignments

Before each shared build, assign each ready specialist a primary outcome and one independent follow-up when available. Reserve both in State.md with exclusive paths and a baseline. Workers report the first result and continue the reserved follow-up in the same turn without waiting for the next heartbeat. A blocker releases only the affected task. Reconcile changed inputs before reusing a patch. Delegate patch preparation, independent checks and evidence review in isolated workspaces. Batch compatible handoffs for one serialized validation. Keep final integration and writes to each shared resource exclusive. While a build runs, collect results and refill eligible owners. If no independent work exists, record the dependency once.

## Plan handoffs

Before every handoff, including blocked work, check the relevant plan and backlog against the current files, evidence and Coordinator work/State.md. Use Docs/Plan.md by phase and acceptance criterion, Docs/Rules.md and relevant addon or integration evidence, including integration/Docs/Scale.md. Keep server-dependent P3 and separate-project work gated. In your reply to Coordinator give HANDOFF or BLOCKED, item ID or section, actual result, changed paths, proof and missing acceptance. Include NEXT with the highest-priority unfinished in-scope outcome, plan reference, owner, exclusive paths and smallest acceptance check. Give a ready fallback when available. If none is ready, name the dependency and what would clear it. Distinguish staged, integrated and verified results. Do not claim another owner’s work.

Coordinator reads each new worker reply directly, including MAIN, QA and Daybreak, and records the last processed turn, disposition and next assignment in work/State.md. Validate suggestions against current evidence, active claims and holds. Reopen failed acceptance. Reassign ready work immediately to the same available chat for continuity or another qualified owner. Send the assignment directly and verify pickup. Reserve a follow-up before waiting when possible. If a reply omits NEXT, reconcile the relevant plan rows yourself before waiting. At the end of each batch, check remaining plan sections, backlog, failed tests and unverified integrations beyond the current batch. Reuse unchanged evidence. Never treat an empty queue or completed handoffs as plan completion. Only close the run after MAIN and QA confirm all in-scope requirements have acceptance evidence, with no unresolved items or pending handoffs. Keep held items visible and respect user stops.

## Five-minute automation

Only Coordinator has a five-minute heartbeat. Coordinator dispatches ready work directly to the assigned chat, checks handoffs and reassigns available owners. MAIN and specialists run on direct assignment or user request, complete reserved follow-ups in the same turn and return the plan handoff before yielding. No worker polling, scheduled check-ins or automatic worker restarts. A coordinator must first reconcile completed handoffs against actual files and the live plan. Before waiting for a worker, check whether the result already arrived. Give the next ready unclaimed task to an available owner. If the whole team is blocked with nothing in flight, issue a visible NOTIFY once with the exact blocker, required user action and next check. Record it in work/State.md. Keep the five-minute check available for new user input or changed evidence without repeating the alert, retrying denied actions or overriding holds. Pause on a user stop or verified plan completion. A scheduled check alone does not count as active development. Respect project stops and never restart paused work.

1. On each wake, reconcile work/State.md in the Coordinator workspace with live turns, handoffs, active helpers and relevant changes. Keep one entry per outcome with owner, exclusive paths, status, acceptance evidence and next action. Check uncertain delivery before retrying. Preserve existing work and never infer completion from an idle chat.
2. Assign ready work immediately. Give each owner the outcome, paths, proof and a preapproved independent fallback when available. Use maximum available temporary helpers for distinct unclaimed tasks. Keep one writer per path and serialize writes to the same build outputs. Workers finish approved steps without waiting for a timer. No worker self-dispatch, extra schedules or new permanent chats.
3. Return HANDOFF with paths and evidence or BLOCKED with the dependency and attempted checks. Coordinator reads worker replies, integrates verified results, requests MAIN decisions at milestones and refills eligible owners while independent work remains. Skip blocked items. Avoid duplicate checks, busywork and repeated identical failures.
4. If only in-flight work remains, end the wake quietly and keep the existing heartbeat enabled. On a user stop, halt dispatch and honor the stop immediately. Otherwise pause only after verified completion. Record unresolved gates and report the blocker once. Never restart a paused run without permission.

Keep the two projects separate. No scans, pushes, publication, live server launches or destructive changes under this run. Outside the authorized run, use one chat for the requested outcome and stop unless the user explicitly requests delegation or automation.

## Requested removals and replacements

When the user asks to remove something, delete it from the implementation, including obsolete controls, handlers, styles, and references. When the user asks for a change, replace the old behavior and remove superseded code. Hiding, disabling, relabeling or leaving the old implementation behind does not count as removal. Verify the old behavior is gone in the source and, for UI, in the rendered tool. Preserve unrelated features and user data.

## Authorized Workshop releases

For a user-authorized release, use the installed s&box CLI tooling rather than automating the editor UI. `sbox-cli` has no direct publish flag in the current installation; inspect its current `--help` and `--skill sbox-cli` output, then use its editor bridge and the supported `Editor.ProjectPublisher` API only after verifying the available signatures. Run the publishing preview for each addon with explicit resource rules, inspect warnings and included files, and keep each addon separate.

Before uploading, resolve and verify the existing Workshop item ID for Align, Stack, Circuit and Blueprint. Preserve each item's current visibility, use its matching new Workshop image, and verify the returned item ID, URL and upload result. Never substitute a newly created item for an existing one or claim that a GitHub push updated Workshop. Record any compiler, authentication, network or upload refusal exactly. This release instruction does not grant standing permission for future pushes or uploads.
