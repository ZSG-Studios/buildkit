# Blueprint API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs:
Shared runs everywhere, Host only on the host (`Server/*.server.csx`), Client is presentation.

Blueprint is built on Sandbox's Duplicator. A blueprint is the Duplicator's own `DuplicationData` JSON
(objects in selection space, bounds, preview models, packages) plus one extra field, `BlueprintOrigin`,
the world transform it was copied around. The Duplicator ignores this field. Blueprint can read a
dupe without it for aimed placement. If original placement is enabled, requesting it without an origin
returns `blueprint.refuse.no_origin`. Host content and placement rules still apply.

Selection uses `LinkedGameObjectBuilder`, copying uses
`DuplicationData.CreateFromObjects`, previews and package installs use `DuplicatorSpawner`, and pastes raise
Sandbox's `ISpawnEvents` with a `DuplicatorSpawner`, so Sandbox's limits treat a paste exactly like a dupe.

## Blueprint format

| Field | Read by Blueprint |
|---|---|
| `Objects` | Required array of serialized roots. Without it the text is not a blueprint. |
| `Bounds` | Optional, defaults to zero. Lifts an aimed paste onto the surface. Must be finite. |
| `Packages` | Optional list of cloud packages, installed by the host before a paste. |
| `BlueprintOrigin` | Optional world transform, needed only for original placement. Must be finite. |

`BlueprintData.Read` ignores other fields. A blueprint has no version number of its own: it follows the engine's
Duplicator JSON, plus the Circuit marker below. The library saves `<name>.json` and imports `.dup` files.
A copy or upload also needs at least one root and has to pass the policy's limits.

## Game item exclusions

At startup call `BlueprintGameItems.Exclude(new[] { "display.graph" })` on the host and every client.
Use exact Circuit catalog IDs or `blueprint` for the whole tool. With no exclusions the usual permissions apply.
The host alias `BlueprintCircuitFormat.ExcludeParts(ids)` uses the same keys. Exclusions last for the script lifetime.
For temporary rules keep the action returned by `BlueprintGameItems.Restrict(ids)` and invoke it in `finally`.
It releases only that scope. Use `Allows(id)` for game menus and `Revision()` to detect changes.

The host checks nested parts before publishing copies, accepting uploaded saves or placing a held clip.
A rule change can also stop queued work. Saved files remain intact. Sandbox lists tools using static metadata,
so excluding Blueprint suppresses its sheet and controls but the native tool row may remain visible.

### Saved Circuit parts

`BlueprintCircuitFormat.Check` runs during the host's cluster walk (at the end of a copy and before a paste
reads anything), including child objects. A component whose `__type` starts with `Circuit`, other than
`CircuitCableView`, needs `CircuitFormat` 2 (`BlueprintCircuitFormat.Version`) and an allowed `CatalogId`
that names exactly that class. `Sandbox.Circuit*` types, another component carrying `CircuitFormat`, and a
cable view without a current Circuit part on the same object are refused `blueprint.refuse.circuit_format`.
A paste whose Circuit classes are not registered on the host is refused `blueprint.refuse.circuit_unavailable`.

An upload runs this check only while a Circuit catalog ID is excluded, and then reports any failure as
`blueprint.refuse.not_allowed`. Otherwise an unsupported save loads and is refused when pasted.

`BlueprintData` leaves out the parts Circuit no longer has (`CircuitMicrophone`, `CircuitVoiceCommandGate`,
`CircuitVoiceSpeaker`) and the wires from them when it reads a save, so it pastes without them. The file is not changed.

### Saved Circuit wires

The same check validates the serialized `Wires` and cable-view `Paths`. Each list accepts at most 64 rows. A row needs format 1, a null
or omitted `Link`, nonblank input and output IDs and a component reference with nonempty object and
component GUIDs. The host refuses malformed rows with `blueprint.refuse.circuit_format` before scene reads.

| Saved `Combine` | Input mode |
|---|---|
| Omitted or 0 | Single |
| 1, 2 | Any, All |
| 3, 4, 5 | Sum, Min, Max |

Rows for one input must agree on a nonzero mode when more than one source feeds it. Each source
component and output pair may appear once per input. Port names compare without regard to case.
The same output can feed several inputs. A cable view may contain only the styled subset.
Circuit owns live port typing. Blueprint remaps object references and preserves `WireLabel` as text.

## Host permission hook

A copy also asks each root it takes what Sandbox's toolgun asks (`IToolgunEvent.OnToolgunSelect`, on the host, with the
caller) and leaves out those cancelled, with any joint, link or wire reaching them (`BlueprintLeftOut`).

Copying checks with `duplicate = true`. The request checks the selected target; the queued copy checks each collected batch before serialization and the full set before publication, so a refused object ends the copy with a notice. Revoking access to one object during the copy returns `blueprint.refuse.not_yours`. Blueprint never calls the guard with `duplicate = false`, and a paste does not call it at all. Keep separate spawn checks for a paste.

| Host API | Purpose |
|---|---|
| `BlueprintBuildGuard.Use( BlueprintBuildRule rule )` | Install the consumer's rule. An object survives a script reload. Passing `null` clears it. |
| `BlueprintBuildGuard.Rule()` | Return the installed rule or `null`. |
| `BlueprintBuildGuard.Allows( Connection caller, GameObject target, bool duplicate )` | Check the additional policy only. Returns true with nothing installed. Stock checks still apply. |
| `BlueprintBuildGuard.Install( func )`, `Current()` | Older form, still works: a delegate that overrides the rule until passed `null`. A script reload can drop it. |

Install once from a server adapter in a game that loads both Blueprint and Safeguard. Skip this example if the game already installs the [Buildkit bridge](../../play/Assets/Server/BuildkitSafeguardBridge.server.csx).

```csharp
public sealed class BlueprintSafeguardRule : BlueprintBuildRule
{
    public override bool Allows( Connection caller, GameObject target, bool duplicate )
    {
        var guard = SafeguardHost.For( Game.ActiveScene );
        return guard.IsValid() && guard.Active && guard.Scene == Game.ActiveScene &&
            guard.AllowsExisting( caller, target,
                duplicate ? SafeguardAction.Duplicate : SafeguardAction.Edit );
    }
}

// Once, from a server adapter
BlueprintBuildGuard.Use( new BlueprintSafeguardRule() );
```

Keep `Allows` read-only. An exception, a nested call to this guard or replacing the rule during a check denies that check. To compose policies, keep the previous `Rule()` and require both to pass.

## Flow
```
Copy:     owner secondary -> RequestCopy [Rpc.Host OwnerOnly] -> FireToolAction -> CanTarget (not for an area)
          -> Hooks().Copy -> Policy.Allow -> finite point -> area reach, or target (world, leaving, access, guard)
          -> last download or copy being made still going (downloading) -> CopyCooldown -> CopiesPerSecondTotal
             (server_busy) -> BlueprintSelector (stops past MaxObjects) -> guard on every object
             -> CopyObjectsPerSecondTotal (server_busy)
          -> runner.EnqueueCopy( BlueprintCopyJob ): the Copy lane serializes it a slice of CopySliceRoots
             roots per step within CopyMsPerTick (skipped on catch-up steps; the answer is Count 0 of
             Total, Copying), records each slice's JSON as it goes, walks the merged blueprint for its
             groups a batch at a step (BlueprintClusters) and refuses group_too_big past MaxGroupObjects
             -> the job's end: MaxChars -> CopyRoom (server_busy) -> content check -> host keeps a
             BlueprintClip and queues a BlueprintDownload; a refusal goes to the player as one line
          -> runner: ReceiveDownload [Rpc.Owner HostOnly] one chunk per player per turn within
             TransferCharsPerSecond and ServerTransferCharsPerSecond -> owner's clipboard holds the JSON
Load:     browser -> BlueprintLibrary.Load -> BlueprintTool.Use -> clipboard.BeginUpload (id n, waiting)
          -> StartUpload(n) [Rpc.Host OwnerOnly] -> Hooks().UploadBegin (Policy.Allow, drops the upload coming in,
             busy while pasting, UploadCooldown, MaxConcurrentUploads, MaxHeldCharsTotal, MaxChars / ChunkChars)
          -> BlueprintPacer: SendUploadChunk(n) from OnUpdate at the mirrored TransferRate -> Hooks().UploadChunk
             (token bucket: faster refuses too_fast) -> BlueprintAssembler -> content check -> BlueprintClip
          -> UploadSettled(n, accepted) [Rpc.Owner HostOnly] -> clipboard.Settle(n): holds upload n only if accepted
Paste:    owner primary -> RequestPaste [Rpc.Host OwnerOnly] -> FireToolAction -> Hooks().Paste
          -> Policy.Allow -> held clip (no_copy, loading, packages) -> busy -> PasteCooldown -> content and
             placement checks -> BlueprintShape.Check on the JSON transforms (finite, reach of every object,
             scale; nothing read yet) -> ISpawnEvents.OnSpawn (Sandbox limits, BuilderPolicy)
          -> the player's read allowance (ReadObjectsPerMinute, refused "cooldown" when spent)
          -> runner.Enqueue: always; nothing is read in the RPC (Count 0 of Total); "queued" (ahead n) only when
             a paste waits ahead of it or no run slot (MaxRunningPastes) is free -> FirePostToolAction (no
             CreatedObjects: the paste is read later)
          -> runner OnFixedUpdate, Paste lane (PasteMsPerTick, skipped on catch-up steps), turns by owner
             (BlueprintOwnerRing), one item per turn while the lane has time:
             -> a queued paste starts when a run slot is free and the tick may read
             -> BlueprintPasteJob.PrepareStep( driver ), one item: walk the next held-blueprint roots for their
                components (BlueprintClusters, kept on the BlueprintClip), or read one slice (consecutive
                components packed to ReadSliceObjects objects, a component another one refers to always in an
                earlier slice) in one batch, within PrepareObjectsPerTick and ServerReadObjectsPerSecond: copy,
                rewrite ids against the runner's BlueprintSceneIds, read switched off with scripts disabled;
                blocklist, measure (finite, reach from the player, scale), strip/freeze, owner; a component past
                MaxGroupObjects refuses group_too_big before anything is read; after the last slice, OnPrepared
             -> Accept: MeasuredFinite -> MeasuredFarthest -> MeasuredScale (no walk) -> building block warm-up
                -> OnUndo (the root, or a BlueprintUndoBundle of the roots with the owner's id: one undo entry,
                one history update; false, the tool gone, drops the paste: "dropped") -> OnCreated
                -> ISpawnEvents.OnPostSpawn
             -> Step (BlueprintPasteBudget, OneItem): one batch of PastePerTick roots within PasteObjectsPerTick
                per paste per tick and ServerPasteObjectsPerTick for all (the step's first root always comes in);
                or the constraint switch-on; or one re-send batch of ReleaseRootsPerTick roots (each networked
                root holding a deferred joint or a link to another root, once) -> "pasted"
             -> a paste whose player left is cancelled; a paste whose bundle was undone cancels
```

Removal (undo of a bundle, `Cancel`, `Discard`): all roots go to
`BlueprintPasteDriver.RemoveRoots` -> `BlueprintRemoval.Take` (NotSaved, frozen, pending; one step at once in
the runner's Removal window) -> runner OnFixedUpdate, Removal lane (`RemovalMsPerTick`, skipped on catch-up
steps): whole roots `Destroy()`ed newest first within each owner’s oldest batch, rotating between owners, within `RemoveObjectsPerTick` objects, then the
undo-bundle sweep in what is left of the lane. 32 roots or more send "Removing n objects".

Every distance and scale check is written so NaN fails it (`!(d <= max)`, not `d > max`), and
`BlueprintData.Read` rejects non-finite bounds or origins. Every copy (connected or area) refuses a
non-finite aim point, since it becomes the blueprint's origin.

The content check is one rule for copies, uploads and pastes: at most `MaxObjects` roots, `MaxTotalObjects`
objects in all and `MaxPackages` cloud packages. An upload is checked before its `BlueprintClip` exists,
because making one starts installing the packages it names. A paste checks again, as the limits may have
tightened since.

### Upload ids
Each `Use` gets the next id from the owner's clipboard, which keeps the upload waiting under it. The host
remembers the id of the upload it is taking (chunks of any other id are dropped) and answers with it. The host
answers uploads in the order they were sent, so `Settle( id, accepted )` holds upload `id` only when accepted
and drops every older upload still waiting: a late answer to an older upload holds that one, as the host
does, never the newest. Reload (`Clear`) forgets every waiting upload, so a late answer can't bring one back.
A download arriving between an upload and its answer is held, and the answer (sent after it) then wins.

### Undo
A paste is one undo entry with one object in it, so Sandbox sends its owner the undo history once per paste
(it sends the whole history each time an object joins an entry). A one-root paste adds the root itself. A
paste of several roots adds a `BlueprintUndoBundle`: a hidden, never-networked object on the host holding the
roots as `Members`, under one hidden root per scene ("blueprint_undo_root"). Undoing the entry destroys the
bundle; one `BlueprintUndoListener` on that root hears `Global.IUndoEvents.OnUndone`, looks each undone object up
in the bundle index (`BlueprintUndoBundle.Find`) and
the bundle removes its members, including queued roots, through
the removal queue (hidden at once, removed over the next steps), so the undo's frame never destroys hundreds of
roots. The bundle is then `IsRemoved`; its paste, if still coming in, skips pending roots, never switches one on,
and ends cancelled. The bundle keeps its paste's `OwnerId`, so its roots are removed in that owner's turns. The
runner checks up to `BlueprintUndoBundle.SweepPerTick` bundle roots a step, 16 at a time in what is left of the
Removal lane, and removes a bundle whose members are all gone, so Sandbox drops the empty entry.

### Bulk cleanup

On the host, `BlueprintRemoval.EnqueueBulk(IReadOnlyList<GameObject> roots, Guid owner)` snapshots
an already authorized list of independent roots. Use it only with the scene's fixed removal driver
running and when the roots can safely remain active until their turn. The queue reserves each root
once, ignoring nulls, duplicates and already pending roots. `BlueprintRemoval.IsPending(root)`
can therefore be true while a bulk root is still enabled.

The Removal lane marks each bulk root `NotSaved`, disables it and destroys it within the normal
step budget. Use `BlueprintRemoval.Take` for player undo and rollback. If a bulk request already
reserved a root, `Take` still disables it immediately without adding a second queue entry.

### Runner
`BlueprintPasteDriver` is one host-only component per scene ("blueprint runner", never networked or saved).
Each fixed update it calls `BlueprintTickMeter.BeginTick( Time.Delta * 1000 )` (true on a catch-up step) and
`EndTick()` around `Tick( catchUp )`, which starts a new tick's read budget (reset only here, not per frame),
frees departed players' state at most once a second, sends queued downloads (network-paced, not in a lane),
runs the Removal lane (`StepRemoval`: queued roots, then the undo-bundle sweep), the Copy lane (`StepCopies`:
one slice of each player's copy per step, see *Flow*) and the Paste lane (`StepPastes`: turns by owner, one
item each, see *Flow*). All three lanes are `BlueprintTickBudget`s whose limits come from the Policy; each
item is timed with `Mark`/`Charge`, so a step spends at most its limit plus one item, and a catch-up step runs
no item. An owner whose read didn't fit the tick's read count goes first next step, and no other paste starts
reading that step, so a big read isn't overtaken forever; an owner that can't act is passed without losing its
place. Owners come from `BlueprintOwners.Connected`, so tests drive simulated owners below the request layer.
It also holds the scene-id snapshot (up to `BlueprintSceneIds.MaxAge`), the joint index connected
copies share (`JointLinks`, rebuilt when the joint count changes or after `JointLinksMaxAge`) and the server read
and copy-object buckets. `StopAll` and a scene change cancel every paste and copy; a player's paste or copy
whose runner is gone is cancelled or dropped the next time they are checked (a copy whose player left is
dropped by the lane). `StopAll` also flushes the removal queue (scene end and tests). With many players each
gets a turn and no step passes a server budget by more than the one item (root, read, copy slice, or chunk)
that guarantees progress.

### Deliberate exceptions to the action chain
The rule chain is `Rpc -> FireToolAction -> CanTarget -> hook`. Blueprint departs from it on purpose:
- `StartUpload`, `SendUploadChunk` and `RequestClear` skip `FireToolAction`: they move or drop text on the
  host and change nothing in the world, so there is no tool action for listeners to price or refuse. The
  paste that later uses the upload goes through the full chain.
- `RequestPaste` skips `CanTarget`: a paste aims at a point, not an object, as in Sandbox's Duplicator paste,
  which doesn't call it either. Reach, limits, the blocklist and Sandbox's spawn events decide instead.

### What the copy reach covers
`MaxPasteDistance` bounds the aim point and every object a paste makes. `MaxCopyDistance` bounds only the
centre of an area copy: the box reaches up to `MaxAreaSize / 2` past it, and *Area takes connected* follows
links and constraints to objects at any distance, as a connected copy does. Everything copied still passes the
caller's access check. A host game wanting a hard copy radius should also lower `MaxAreaSize`, or refuse area
copies through `Allow`.

## Shared
| Name | Signature | Notes |
|---|---|---|
| `BlueprintTool` | `ToolMode, ICustomSettingsSheet`, ClassName `blueprint` | The toolgun tool. Primary pastes, secondary copies, reload clears. Stable class name. |
| `BlueprintTool.AreaSelect` | `[Property] bool` | Copy an area box instead of the aimed object and what's connected. Settings are ordered: copy group 0-2, paste group 10-12. |
| `BlueprintTool.AreaSize` | `[Property] float` (32..4096) | Edge of the area box; the host clamps to `BlueprintPolicy.MaxAreaSize`. |
| `BlueprintTool.ClampPlayerArea` / `PreviewArea` / `HostAreaLimit` | `static float ClampPlayerArea( float )`, `BBox PreviewArea( Vector3 )`, `[Sync( FromHost )] float` | Player sizes are held to 32..4096 (NaN becomes 32). The box drawn also stays within the host's limit, without changing the saved setting. |
| `BlueprintTool.IsPasting` / `IsCopying` | `bool` | From the synced progress counts. |
| `BlueprintTool.RequestPaste` | `[Rpc.Host( OwnerOnly )] void RequestPaste( SelectionPoint, float yaw, bool frozen, bool original, bool constraints )` | The owner's paste request with explicit options. |
| `BlueprintTool.AreaConnected` | `[Property] bool` | Area copies also take what's connected. |
| `BlueprintTool.PasteFrozen` / `PasteAtOriginal` / `KeepConstraints` | `[Property] bool` | Paste options. |
| `BlueprintTool.PasteDone` / `PasteTotal` | `[Sync( FromHost )] int` | Running paste progress for the status line. |
| `BlueprintTool.CopyDone` / `CopyTotal` | `[Sync( FromHost )] int` | Running copy progress (roots serialized) for the status line, mirrored by `ShareHostState()`. |
| `BlueprintTool.HostAllowsOriginal` | `[Sync( FromHost )] bool` | The host's `AllowOriginalPosition`, mirrored by `ShareHostState()` so the original-position ghost and crosshair show a refusal. |
| `BlueprintTool.CanPlace` | `bool CanPlace( SelectionPoint )` | Whether the crosshair and ghost show a paste as possible: something held, no paste of yours running, and at the original position only when the host allows it and the blueprint has an origin. |
| `BlueprintTool.Status` | `ToolStatus?` | Plain numbers, since the HUD shows status text as it is and scripts can't translate: `"3/40"` while pasting, `"12/500"` while a copy is being made, `"50%"` while a download comes in, `"40"` (objects) while holding. The primary hint reads *Pasting* during a paste, the secondary *Copying* while a copy is being made. |
| `BlueprintTool.Clipboard` | `BlueprintClipboard` | The owner's held blueprint, waiting uploads, download and ghost (empty on other machines). |
| `BlueprintTool.TransferChunkChars` / `TransferMaxChars` | `[Sync( FromHost )] int` | The host's transfer limits, mirrored for uploads. |
| `BlueprintTool.TransferRate` | `[Sync( FromHost )] int` | The host's `TransferCharsPerSecond`, mirrored so the owner paces uploads; -1 for no limit. |
| `BlueprintTool.Upload` / `PumpUpload( seconds )` | `BlueprintPacer` / `void` | Owner: the upload going out, and sending what its pace allows now (called from `OnUpdate`). |
| `BlueprintTool.CopyText` / `CopyCount` | `string` / `int` | The owner's held blueprint (null and 0 elsewhere). |
| `BlueprintTool.Use` | `string Use( string json )` | Owner: upload a blueprint under the next upload id; it is held once the host accepts that upload (a refused upload keeps the previous one). Returns null or a reason code. Example: `tool.Use( library.Load( "", "car" ) )`. |
| `BlueprintClipboard` | `Data, Download, Ghost, PendingCount`, `Hold( BlueprintData )`, `Clear()`, `int BeginUpload( BlueprintData )`, `bool Settle( id, accepted )`, `Receive( index, count, length, chunk, maxChars )`, `CanPreview( Connection )` | Owner state, one per tool (see *Upload ids*). `Hold` keeps waiting uploads, `Clear` forgets them. `Settle` returns false and changes nothing for an id that isn't waiting. Example: `var id = clipboard.BeginUpload( data ); clipboard.Settle( id, true );` |
| `BlueprintHost.Hooks()` | `BlueprintHostHooks` | Its `Host` is set on the host only; on clients every action is refused. |
| `BlueprintHostHooks.Copy` | `(BlueprintSelection)` | Text = blueprint JSON, Count = roots. |
| `BlueprintHostHooks.UploadBegin` | `(Connection, int, int)` | (caller, characters, chunks). |
| `BlueprintHostHooks.UploadChunk` | `(Connection, int, string)` | (caller, index, text). Done with Count once complete. |
| `BlueprintHostHooks.Paste` | `(BlueprintPasteRequest)` | Starts a queued paste; Total = roots. |
| `BlueprintHostHooks.Progress` | `(Connection)` | Count of Total roots in; Done when none is running; null without a host. |
| `BlueprintHostHooks.Clear` | `(Connection)` | Forgets the caller's blueprint and upload. |
| `BlueprintSelection` | `Caller, Player, Target, Point, Yaw, Area, AreaSize, AreaConnected, CanAccess, Send` | `Send( BlueprintChunk ) -> bool` delivers the copy's download chunks as the host paces them (false or a throw ends the download); null sends nothing. `CanAccess` null uses `OwnableExtensions.HasAccess( go, caller )`. An area copy needs `Player` and a `Point` within `MaxCopyDistance` of them. |
| `BlueprintPasteRequest` | `Caller, Player, Point?, Yaw, Frozen, AtOriginal, KeepConstraints, OnCreated, OnUndo` | `OnUndo( go ) -> bool` (`Func<GameObject, bool>`) gets the one object to add to the undo entry: the root, or a `BlueprintUndoBundle` for several; returning false (the tool or its player is gone) drops the paste with `dropped`, so nothing lands without an undo entry. `OnCreated( roots )` runs after it, once, before the first root appears (later, from the runner, for a queued paste); the tool tracks them there. Every paste, also at the original position, needs `Player`. |
| `BlueprintResult` | `Reason, Count, Total, Text, Done, Copying, Refused`, `static Refuse( reason )` | Every hook's answer. `Copying`: the action carries on over the next steps (a copy being made in the Copy lane), Count of Total so far. |
| `BlueprintPolicy.MaxPasteSeconds` | `const double` | 120 seconds from the host paste request, including queue time and pauses under load. |
| `BlueprintPolicy.MaxRemovalSeconds` | `const double` | 120 second removal target. Late work stays queued. |
| `BlueprintPolicy.Current()` | `BlueprintPolicy` | Limits: `MaxObjects` 500 (roots), `MaxTotalObjects` 2000 (roots and every child), `MaxCopyDistance` 8192 (area copy centre), `MaxChars` 8M, `ChunkChars` 16k, `PastePerTick` 4, `PasteObjectsPerTick` 64, `ServerPasteObjectsPerTick` 32, `PrepareObjectsPerTick` 8, `PasteMsPerTick` 1.5 ms (Paste lane), `ReadSliceObjects` 8 (objects per read slice), `MaxGroupObjects` 24 (a component past this is refused group_too_big; 0 lifts it), `CopyMsPerTick` 1.0 ms (Copy lane), `CopySliceRoots` 16 (roots per copy slice), `RemovalMsPerTick` 0.5 ms, `RemoveObjectsPerTick` 64, `ReadObjectsPerMinute` 4000 (per player), `ServerReadObjectsPerSecond` 400, `CopyObjectsPerSecondTotal` 1000, `ReleaseRootsPerTick` 8, `TransferCharsPerSecond` 256k, `ServerTransferCharsPerSecond` 4M, `MaxHeldCharsTotal` 64M, `CopiesPerSecondTotal` 8 (README, Performance and limits), `MaxAreaSize` 4096, `MaxPasteDistance` 8192 (aim point and every pasted object), `MaxScale` 100 (largest world scale axis of any pasted object), `PasteCooldown` 1 s, `CopyCooldown` 0.5 s (between two copies; a copy refused before any work doesn't start it), `UploadCooldown` 1 s (between two upload starts; a start refused for the cooldown drops the upload coming in), `MaxRunningPastes` 8 (pastes of all players running at once, later ones queue; 0 for no cap), `MaxPackages` 100 (cloud packages one blueprint may name), `AllowOriginalPosition`, `Allow( Connection ) -> reason`, `MaxChunks`, `MaxConcurrentUploads` (server rate over player rate, 16), `Reset()`. Example: `BlueprintPolicy.Current().MaxObjects = 200;` |
| Changing limits | | Every limit on `BlueprintPolicy.Current()`, `PasteCooldown` included, can be written at any time while the game runs, from a host's own server script; the host reads it at the next action. |
| `BlueprintData` | `static Write( DuplicationData, Transform origin )`, `static WriteNode( DuplicationData, Transform origin ) -> JsonObject`, `static Read( string )`, `static From( JsonObject, string text )`, `Objects, Bounds, Origin?, Packages, Text, Count, TotalObjects, ToDuplication()` | Blueprint JSON. A copy builds its data with `WriteNode` and `From` instead of reading back its own text. `Read` and `From` return null for anything that isn't one, or whose bounds or origin aren't finite. |
| `BlueprintData.OriginKey` | `const "BlueprintOrigin"` | Stable JSON field name. |
| `BlueprintPlacement` | `OnSurface( point, yaw, bounds )`, `Origin( point, yaw )`, `NormalizeYaw( yaw )`, `IsFinite( Vector3 / Transform / BBox )` | Shared by the ghost and the host. |
| `BlueprintChunks` | `Split( text, size )`, `Count( length, size )` | Transfer chunking. |
| `BlueprintChunk` | `Index, Count, Length, Text` | One transfer chunk. |
| `BlueprintPacer` | `Start( id, text, chunkChars, charsPerSecond )`, `Take( seconds ) -> List<BlueprintChunk>`, `Stop()`, `Id, IsActive, Sent, Count`, `const Margin` 0.9 | Owner-side upload pacing: a first burst of one second's rate, then 90% of the rate; a rate of 0 or less sends everything at once. |
| `BlueprintAssembler` | `Begin( total, count, maxChars, chunkChars )`, `Add( index, chunk )`, `Text()`, `Reset()`, `IsComplete, IsActive, Progress, ReservedChars` | Rebuilds a transfer, refusing anything outside its limits. |
| `BlueprintLibrary` | `new( root = "blueprint" )`, `Folders, Blueprints, Exists, Save, Load, ImportFiles, Import, Move, Rename, Delete, CreateFolder, DeleteFolder`, `static CleanName, CleanFolder, Parent, Join` | Files in `FileSystem.Data/blueprint/`, `<name>.json`. Changes return null or a reason code. |
| `BlueprintLook` | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |

## Host (`Server/*.server.csx`)
| Name | Signature | Notes |
|---|---|---|
| `BlueprintServerHost` | `Copy, UploadBegin, UploadChunk, Paste, Progress, Clear`, `UploadRoom( session, length, policy )`, `CopyRoom( session, length, policy )`, `ContentRefusal( data, policy )` | The hook bodies. `Copy` selects and answers Copying; the copy is made in the Copy lane. `UploadRoom` and `CopyRoom` return null or `server_busy` for the server-wide upload and memory caps; `ContentRefusal` is the content check (also called at the end of a sliced copy). `Progress` answers the paste of the caller, or their copy in the lane (`Copying`). |
| `BlueprintSelector` | `Connected( target, canAccess, cap = 0, links = null )`, `Area( scene, box, connected, canAccess, cap = 0, links = null )`, `AreaBox( center, size, max )`, `JointLinks( scene )`, `BuildJointLinks( scene, out count )`, `IsLeaving( go )` | `IsLeaving`: the root is `NotSaved` or waiting in the removal queue; such roots, and joints through them, are never selected, indexed or followed, and a copy aimed at one is refused `no_target`. Area takes roots with an `Ownable` whose origin is in the box. Also follows joint components from either end (physics lists a joint only once it is built), indexed by `JointLinks` (both directions; `links` passes the runner's shared index, null builds one) and walked breadth-first from the selection. With a `cap` above 0 a selection stops once it has more than `cap` objects. Skips players, world, blocked objects. |
| `BlueprintBlocklist` | `IsBlocked( Component )`, `FindBlocked( GameObject )`, `FindBlocked( IEnumerable<GameObject> )` | The Duplicator's blocked component list, checked again on the host, including the legacy fogs and action graph components. `IActionComponent` is unavailable to scripts, so action graphs are matched by Sandbox's `SimpleActionComponent` base (every engine action component); a game's own compiled class implementing only the interface is not caught. |
| `BlueprintSanitizer` | `Prepare( JsonArray, Scene )`, `CollectIds( node )`, `FreshIds( ids )`, `Rewrite( node, ids, BlueprintSceneIds )`, `ReadGuid( node )`, `const IdKey` | New ids, internal references follow, outside references cleared. A held blueprint's ids are collected once, by its groups walk (`BlueprintClusters.Ids`); a paste rewrites one root at a time. A resource's `{Id, Path}` id is left alone. |
| `BlueprintSceneIds` | `new( scene )`, `Contains( id )`, `NewTick()`, `Walks`, `GatheredAt`, `const MaxAge` 2 s, `const MaxAbsent` | The scene's object and component ids (as `Guid`), gathered on first use. The runner keeps one (`SceneIds`) for every paste for up to `MaxAge`; an id it lacks walks again at most once per tick (after `NewTick`) and is then remembered as absent. |
| `BlueprintClusters` | `static Find( JsonArray )`, `Step( JsonArray, BlueprintPasteDriver, maxRoots = 0 ) -> bool`, `Groups, Ids, Sizes, Walked, IsComplete, Largest, TooBig, GroupCap` | A blueprint's roots as strongly connected components (iterative Tarjan over the ids each root defines and references, no recursion): roots referring to each other in a cycle are one component; everything else is split. `Groups` is in read order (a component another one refers to first), members in blueprint order. `Step` walks roots within the driver's read budget (a null driver walks them all), at most `maxRoots` per call (0 for no limit), and returns true once all are walked. `GroupCap` (set from the policy before walking) makes a root alone bigger than the cap mark `TooBig` during the count, without walking the rest of its tree; a component past the cap is found by `Largest` after the walk and refused by the caller. Kept on the `BlueprintClip` so only the first paste walks. |
| `BlueprintShape` | `static Read( JsonArray )`, `Check( placement, from, maxDistance, maxScale ) -> reason`, `Count, Roots`, `static ReadVector, ReadRotation` | Every object's transform read once from a held blueprint's JSON (`BlueprintClip.Shape`), so finite, reach and scale refusals happen before reading anything. |
| `BlueprintPasteJob` | `new( scene, owner, data, placement, frozen, keepConstraints )`, `Prepare()`, `PrepareStep( driver )`, `Clusters`, `ReadObjects`, `IsReading`, `IsOrphaned`, `RefreshTargets`, `IsFinite()`, `FarthestFrom( point )` (infinity for a non-finite position), `LargestScale()`, `MeasureFrom`, `MeasuredFinite, MeasuredFarthest, MeasuredScale`, `Bundle`, `ReadProgress`, `AllIn`, `Discard()`, `Step( n )`, `Step( BlueprintPasteBudget )`, `SizeOf( i )`, `RunToEnd()`, `Cancel()`, `Roots, Spawned, Total, TotalObjects, IsPrepared, IsReleasing, IsDone, IsCancelled, OwnerId, Owner, Ids, OnPrepared, Refusal, Warmup` | One paste. `PrepareStep( driver )` does one item per call: walks the next roots for their components, or reads one slice (consecutive components packed to `ReadSliceObjects` objects; a component another refers to is always in an earlier slice, where the engine resolves the reference) in one batch, and returns null while more is left; a component (or single root) past `MaxGroupObjects` refuses `group_too_big` before anything is read; with `MeasureFrom` set each slice is measured as it is read (finite, farthest from the point, largest scale), so the checks after the last read need no walk; once all are in it runs `OnPrepared` (null or a refusal, which discards it). `Prepare()` reads it all at once. `IsOrphaned`: its scene or runner is gone, or the runner no longer holds it. `RefreshTargets`: roots re-sent after release (deferred joints, links to another root). `Step` waits for `Warmup` (building block models from `BuilderBuildQueue.Prewarm`), spawns roots within the budget, then releases constraints a few roots per tick; with the budget's `OneItem` it returns after one item (a batch of roots, the switch-on, or a re-send batch) and stops at its `DeadlineMs`. A paste whose `Bundle` was undone cancels, and roots pending removal are never switched on. `Cancel` and `Discard` remove through `BlueprintPasteDriver.RemoveRoots`. `Step( n )` is n roots with no object cap. |
| `BlueprintPasteJob` deadline | `ExpiresAtMs`, `Expired( double nowMs )`, `Expire()`, `TimeoutReason` | The host sets an absolute deadline in milliseconds. Jobs constructed directly default to positive infinity. An unfinished job expires at or after the deadline. `Expire()` stops the job and queues partial roots for removal. Cleanup can continue beyond the deadline. |
| `BlueprintPasteBudget` | `Stamp, Roots, Objects, Release, AtLeastOne, OneItem, DeadlineMs, Items, Rooted, Released, Spent, Spend( n )` | One paste's share of a step, kept for the whole step so several turns share it. The runner reuses the objects across steps and resets one when its `Stamp` is older than the step. |
| `BlueprintPasteDriver` | `static Find( scene )`, `static For( scene )`, `static StopAll( scene )`, `static Running( scene )`, `static Queued( scene )`, `static RemoveRoots( scene, roots, owner, neverNetworked )`, `Tick()`, `Tick( catchUp )`, `StepPastes()`, `StepPastes( catchUp )`, `StepCopies( catchUp ) -> int`, `StepRemoval( catchUp ) -> int`, `SendDownloads( now )`, `NewTick()`, `TryReserve( objects )`, `CanRead()`, `HasSlot()`, `ReadAllowance()`, `TakeCopySlot( now, perSecond )`, `TakeCopyObjects( now, objects )`, `Run( job )`, `Enqueue( job )`, `EnqueueCopy( job )`, `Position( job )`, `Holds( job )`, `JointLinks()`, `Paste, Copy, Removal` (`BlueprintTickBudget` lanes), `Owners` (`BlueprintOwnerRing`), `RunningCount, QueuedCount, PreparedThisTick, SpawnedThisStep, TurnsThisStep, SceneIds, JointLinkBuilds`, `const JointLinksMaxAge` 1 s | The scene's one runner (see *Runner*). `StopAll` cancels every paste and copy without notice, resets the ledgers and flushes the removal queue. `TryReserve` needs time left in the Paste lane, then spends the tick's read count (reset only by `NewTick`; the first read of a tick always passes it) and the server read bucket. `StepCopies` gives every copy one item per step while the lane has time and drops copies whose player left; it returns how many roots were serialized. `RemoveRoots` hands every batch to `BlueprintRemoval.Take` in the Removal lane (with the "Removing n objects" notice from 32). |
| `BlueprintCopyJob` | `new( scene, session, owner, objects, origin, send )`, `Step( sliceRoots ) -> bool`, `Stop()`, `OwnerId, Done, Total, Slices, IsDone` | One copy made in the Copy lane. `Step( sliceRoots )` is one item: it serializes the next `sliceRoots` selected roots as one batch (invalid and pending ones dropped), recording each slice's JSON, and once every root is done walks the merged blueprint a batch at a step, refuses `group_too_big` past `MaxGroupObjects`, then runs the checks (MaxChars, `CopyRoom`, content), holds the blueprint and starts its download. A refusal goes to the player as one line. `Stop` drops it without a refusal (the player left, or the scene is ending). |
| `BlueprintUndoBundle` | `static Create( scene, roots )`, `static Create( scene, roots, owner )`, `OwnerId`, `IsRemoved`, `Members`, `RemoveMembers()`, `Check( budget )`, `static Sweep( budget )`, `static Watched()`, `static Find( go )`, `static Undone( UndoEvent ) -> int`, `static Root( scene )`, `static Indexed()`, `const SweepPerTick` 64 | Host-only undo holder (see *Undo*), not itself an undo listener. |
| `BlueprintCopyMerge` | `new()`, `Append( DuplicationData slice )`, `WriteText( sliceTexts, origin )`, `WriteNode( origin )`, `Data`, `Slices` | Joins copy slices made by separate `DuplicationData.CreateFromObjects` calls into one: objects in order, bounds unioned, preview models and packages (deduplicated). Shown equal to one call by `BlueprintCopyMergeTests`. `WriteText` assembles the blueprint text from the per-slice texts the copy job recorded (no step writes the whole text); `WriteNode` builds the tree, moving the objects into it, so `BlueprintData.From` takes the two together without parsing. |
| `BlueprintUndoListener` | `Component, Global.IUndoEvents` | The one undo listener per scene, on the hidden undo root; hands each undo to `BlueprintUndoBundle.Undone`. |
| `BlueprintDownload` | `Start( text, chunkChars, sender )`, `SendNext()`, `Reset()`, `IsActive, NextLength, Sent, Count, Rate` | One player's queued copy download; chunks are cut as they go. |
| `BlueprintRate` | `Refill( now, rate, capacity )`, `TrySpend( n )`, `Reset()`, `Tokens` | A token bucket; the first refill starts full. |
| `BlueprintConstraints` | `IsConstraintObject, Strip, Freeze, Defer, Release, Enable( objects, components, targets, networked = null ), Refresh( target )` | Paste options on read objects. `Enable` switches deferred joints on and lists each networked root to re-send once. |
| `BlueprintSpawnEvents` | `Allow( scene, spawner, at, player )`, `Spawned( ... )` | Sandbox's `ISpawnEvents` for pastes. |
| `BlueprintClip` | `new( data, copiedShape = null )`, `Data, Spawner, IsReady, Shape, HasShape, Clusters`, `static PackageRefusal( ready, completed )` | A player's held blueprint on the host; `Clusters` is walked by its first paste and reused. |
| `BlueprintCallers` | `For( Connection )`, `Forget( Connection )`, `Prune()`, `Count()`, `HeldChars( except )`, `Uploading( except )`, `Downloading( into )`, `Adopt( Guid, BlueprintCaller )`, `Release( Guid )` | Per-player host state (`BlueprintCaller`: `Clip, CopyJob, Upload, UploadRate, ReadRate, Download, Job, LastPaste, LastCopy, LastUpload, IsPasting, HeldChars, TakeReads( now, objects ), Stop()`; `IsPasting` cancels an orphaned paste and reads false; `Stop` also drops the copy in the lane). `Prune` runs from the runner at most once a second and on every copy, upload and paste: players who left lose their state and their paste, copy and transfers stop. `Adopt` and `Release` are for tests. |
| `BlueprintCircuitFormat` | `const Version` 2, `const Refusal`, `ExcludeParts( ids )`, `Allowed( roots )`, `Check( root, required = null )`, `PreparePaths( root, ids, origin, placement )` | See *Saved Circuit parts*. `Check` returns -1 unsupported, 0 ordinary, 1 current Circuit. `PreparePaths` moves fixed cable points and drops points anchored outside the paste. |
| `BlueprintRemoval` / `BlueprintRemovalQueue` | `Queue(), EnqueueBulk, Take, Step, IsPending, Flush, Forget, Clear` | The one removal queue (see *Undo* and *Bulk cleanup*). |
| `BlueprintOwners`, `BlueprintOwnerRing`, `BlueprintClock`, `BlueprintTickBudget`, `BlueprintTickMeter` | | Scheduling support for the runner and its tests, not consumer extension points. |
| `BlueprintRefuse.Send` | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal (generated, in `Shared/BlueprintKit.csx`). |

## Client
| Name | Signature | Notes |
|---|---|---|
| `BlueprintBrowser` | `static BlueprintBrowser Build( Panel body, BlueprintTool tool )`, `Build( body, tool, root )`, `ShowHolding()`, `HoldingText`, `SettingsSheet`, `Open( folder )`, `Select( name )`, `Delete()`, `CancelDelete()`, `Folder`, `Selected`, `ConfirmingDelete`, `const ConfirmSeconds` 3 | Delete takes two clicks within `ConfirmSeconds` on the same selection (the button reads `#blueprint.browser.confirm_delete` in between; any other action cancels); with no file selected it deletes the open folder if empty and goes up. `root` is the library folder (tests). The browser sheet. Loads `blueprint/Client/BlueprintBrowser.scss`. Buttons are Sandbox's `UIButton`, icons `IconPanel`. Sandbox draws only the custom sheet for a tool that has one, so the browser ends with a `UISheet` (`SettingsSheet`) of the tool's `[Property]` rows, as Align's sheet does. Every label is a `"#blueprint.key"` token the engine resolves. Export copies a file's text to the clipboard. Import lists local .dup files at the library root and saves a validated copy into the open folder. Move uses the folder picker. Long lists use the native scrollbar. |
| `BlueprintNotice` | `static NoticePanel Show( string phrase )` | A notice on this machine only, from a phrase key (`".refuse."` keys show as refusals). Sandbox's local notices show text as given, so its label is switched back to resolving the phrase. Example: `BlueprintNotice.Show( "blueprint.refuse.missing" );` |
| `BlueprintGhost` | `Load( BlueprintData )`, `Prepare( revision )`, `NeedsModels`, `Revision`, `Draw( DebugOverlaySystem, Transform, Color )` | The tinted paste preview. The tool loads its models a frame after the blueprint is held. |

## Refusal reason codes
`blueprint.refuse.` + `not_yours, no_target, unavailable, nothing_selected, too_many, too_big, too_large, bad_file,
bad_transfer, no_copy, loading, packages, too_many_packages, busy, downloading, server_busy, too_fast, cooldown, dropped, paste_timeout, copy_cooldown, upload_cooldown, too_far, original_off, no_origin, not_allowed, blocked, group_too_big,
circuit_format, circuit_unavailable, empty, bad_name, exists, missing, not_empty`. Phrases are in `Assets/blueprint/blueprint.lang`.
`busy`: the player's own paste is still running. `downloading`: the player's last copy is still being sent or made.
`group_too_big`: a component of roots referring to each other in a cycle (or one root alone) holds more than
`MaxGroupObjects` objects; refused at copy, in the Copy lane, and at paste, before anything is read.
`server_busy`: a server-wide cap is full (`CopiesPerSecondTotal`, `CopyObjectsPerSecondTotal`, `MaxConcurrentUploads`, `MaxHeldCharsTotal`).
`cooldown`: also a paste over the player's `ReadObjectsPerMinute`. `dropped`: a queued paste whose tool was gone when it was read.
`too_fast`: upload chunks came in faster than `TransferCharsPerSecond`. A paste over `MaxRunningPastes` or the
read budget is not refused: it queues and the player gets the `blueprint.queued` notice (token `ahead`).
