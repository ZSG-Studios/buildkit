# Blueprint API

Public names other code may use. Keep this current when adding or changing one. Side is where it runs:
Shared runs everywhere, Host only on the host (`Server/*.server.csx`), Client is presentation.

Blueprint is built on Sandbox's Duplicator. A blueprint is the Duplicator's own `DuplicationData` JSON
(objects in selection space, bounds, preview models, packages) plus one extra field, `BlueprintOrigin`,
the world transform it was copied around. The Duplicator ignores the extra field, so every blueprint is a
valid dupe and every dupe a valid blueprint. Selection uses `LinkedGameObjectBuilder`, copying uses
`DuplicationData.CreateFromObjects`, previews and package installs use `DuplicatorSpawner`, and pastes raise
Sandbox's `ISpawnEvents` with a `DuplicatorSpawner`, so Sandbox's limits treat a paste exactly like a dupe.

## Flow
```
Copy:     owner secondary -> RequestCopy [Rpc.Host OwnerOnly] -> FireToolAction -> CanTarget -> Hooks().Copy
          -> finite point -> target / area reach -> CopyCooldown -> BlueprintSelector
          -> DuplicationData.CreateFromObjects -> content check -> host keeps a BlueprintClip
          -> ReceiveDownload [Rpc.Owner HostOnly] x chunks -> owner's clipboard holds the JSON (ghost, save)
Load:     browser -> BlueprintLibrary.Load -> BlueprintTool.Use -> clipboard.BeginUpload (id n, waiting)
          -> StartUpload(n) + SendUploadChunk(n) x chunks [Rpc.Host OwnerOnly] -> Hooks().UploadBegin (UploadCooldown) / UploadChunk
          -> BlueprintAssembler -> content check -> BlueprintClip
          -> UploadSettled(n, accepted) [Rpc.Owner HostOnly] -> clipboard.Settle(n): holds upload n only if accepted
Paste:    owner primary -> RequestPaste [Rpc.Host OwnerOnly] -> FireToolAction -> Hooks().Paste
          -> policy, cooldown, MaxRunningPastes and content checks -> ISpawnEvents.OnSpawn (Sandbox limits, BuilderPolicy) -> BlueprintPasteJob.Prepare
          (sanitize, read switched off with scripts disabled, a NaN/infinite transform refuses, blocklist,
          strip/freeze, owner) -> IsFinite -> reach check on every object read (FarthestFrom) -> scale check
          (LargestScale <= MaxScale) -> building block warm-up -> Track + one undo entry
          -> ISpawnEvents.OnPostSpawn -> FirePostToolAction (CreatedObjects = the roots)
          -> BlueprintPasteDriver steps PastePerTick roots per tick, cancelling the paste once its player left
```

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
The tool's `OnCreated` adds every root of a paste with `AddUndoObject` under one new group number per paste,
so Sandbox keeps one entry for the whole paste: one undo removes it all, also the roots still queued, and the
driver then skips them and ends the paste cancelled. Sandbox's undo entry sends its owner the history once per
object added, and `ToolMode` only adds one object at a time, so a large paste sends that many small history
updates.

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
| `BlueprintTool.AreaSize` | `[Property] float` (16..4096) | Edge of the area box; the host clamps to `BlueprintPolicy.MaxAreaSize`. |
| `BlueprintTool.AreaConnected` | `[Property] bool` | Area copies also take what's connected. |
| `BlueprintTool.PasteFrozen` / `PasteAtOriginal` / `KeepConstraints` | `[Property] bool` | Paste options. |
| `BlueprintTool.PasteDone` / `PasteTotal` | `[Sync( FromHost )] int` | Running paste progress for the status line. |
| `BlueprintTool.Status` | `ToolStatus?` | Plain numbers, since the HUD shows status text as it is and scripts can't translate: `"3/40"` while pasting, `"50%"` while a download comes in, `"40"` (objects) while holding. The primary hint reads *Pasting* during a paste. |
| `BlueprintTool.Clipboard` | `BlueprintClipboard` | The owner's held blueprint, waiting uploads, download and ghost (empty on other machines). |
| `BlueprintTool.TransferChunkChars` / `TransferMaxChars` | `[Sync( FromHost )] int` | The host's transfer limits, mirrored for uploads. |
| `BlueprintTool.CopyText` / `CopyCount` | `string` / `int` | The owner's held blueprint (null and 0 elsewhere). |
| `BlueprintTool.Use` | `string Use( string json )` | Owner: upload a blueprint under the next upload id; it is held once the host accepts that upload (a refused upload keeps the previous one). Returns null or a reason code. Example: `tool.Use( library.Load( "", "car" ) )`. |
| `BlueprintClipboard` | `Data, Download, Ghost, PendingCount`, `Hold( BlueprintData )`, `Clear()`, `int BeginUpload( BlueprintData )`, `bool Settle( id, accepted )`, `Receive( index, count, length, chunk, maxChars )` | Owner state, one per tool (see *Upload ids*). `Hold` keeps waiting uploads, `Clear` forgets them. `Settle` returns false and changes nothing for an id that isn't waiting. Example: `var id = clipboard.BeginUpload( data ); clipboard.Settle( id, true );` |
| `BlueprintHost.Hooks()` | `BlueprintHostHooks` | Filled in on the host; every hook is null on clients. |
| `BlueprintHostHooks.Copy` | `Func<BlueprintSelection, BlueprintResult>` | Text = blueprint JSON, Count = roots. |
| `BlueprintHostHooks.UploadBegin` | `Func<Connection, int, int, BlueprintResult>` | (caller, characters, chunks). |
| `BlueprintHostHooks.UploadChunk` | `Func<Connection, int, string, BlueprintResult>` | (caller, index, text). Done with Count once complete. |
| `BlueprintHostHooks.Paste` | `Func<BlueprintPasteRequest, BlueprintResult>` | Starts a queued paste; Total = roots. |
| `BlueprintHostHooks.Progress` | `Func<Connection, BlueprintResult>` | Count of Total roots in; Done when none is running. |
| `BlueprintHostHooks.Clear` | `Func<Connection, BlueprintResult>` | Forgets the caller's blueprint and upload. |
| `BlueprintSelection` | `Caller, Player, Target, Point, Yaw, Area, AreaSize, AreaConnected, CanAccess` | `CanAccess` null uses `OwnableExtensions.HasAccess( go, caller )`. An area copy needs `Player` and a `Point` within `MaxCopyDistance` of them. |
| `BlueprintPasteRequest` | `Caller, Player, Point?, Yaw, Frozen, AtOriginal, KeepConstraints, OnCreated` | `OnCreated( roots )` runs once before the first root appears; the tool tracks and undoes them there. Every paste, also at the original position, needs `Player`. |
| `BlueprintResult` | `Reason, Count, Total, Text, Done, Refused`, `static Refuse( reason )` | Every hook's answer. |
| `BlueprintPolicy.Current()` | `BlueprintPolicy` | Limits: `MaxObjects` 500 (roots), `MaxTotalObjects` 5000 (roots and every child), `MaxCopyDistance` 8192 (area copy centre), `MaxChars` 8M, `ChunkChars` 16k, `PastePerTick` 4, `MaxAreaSize` 4096, `MaxPasteDistance` 8192 (aim point and every pasted object), `MaxScale` 100 (largest world scale axis of any pasted object), `PasteCooldown` 1 s, `CopyCooldown` 0.5 s (between two copies; a copy refused before any work doesn't start it), `UploadCooldown` 1 s (between two upload starts; a start refused for the cooldown drops the upload coming in), `MaxRunningPastes` 0 (pastes of all players running at once, 0 for no cap), `MaxPackages` 100 (cloud packages one blueprint may name), `AllowOriginalPosition`, `Allow( Connection ) -> reason`, `MaxChunks`, `Reset()`. Example: `BlueprintPolicy.Current().MaxObjects = 200;` |
| `BlueprintData` | `static Write( DuplicationData, Transform origin )`, `static Read( string )`, `Objects, Bounds, Origin?, Packages, Text, Count, TotalObjects, ToDuplication()` | Blueprint JSON. `Read` returns null for anything that isn't one, or whose bounds or origin aren't finite. |
| `BlueprintData.OriginKey` | `const "BlueprintOrigin"` | Stable JSON field name. |
| `BlueprintPlacement` | `OnSurface( point, yaw, bounds )`, `Origin( point, yaw )`, `NormalizeYaw( yaw )`, `IsFinite( Vector3 / Transform / BBox )` | Shared by the ghost and the host. |
| `BlueprintChunks` | `Split( text, size )`, `Count( length, size )` | Transfer chunking. |
| `BlueprintAssembler` | `Begin( total, count, maxChars, chunkChars )`, `Add( index, chunk )`, `Text()`, `Reset()`, `IsComplete, IsActive, Progress` | Rebuilds a transfer, refusing anything outside its limits. |
| `BlueprintLibrary` | `new( root = "blueprint" )`, `Folders, Blueprints, Exists, Save, Load, Rename, Delete, CreateFolder, DeleteFolder`, `static CleanName, CleanFolder, Parent, Join` | Files in `FileSystem.Data/blueprint/`, `<name>.json`. Changes return null or a reason code. |
| `BlueprintLook` | `Valid`, `Invalid`, `Accent`, `GhostValid`, `GhostInvalid`, `Ghost( bool )` | Shared look (generated from `shared/Kit.csx.tmpl`). |

## Host (`Server/*.server.csx`)
| Name | Signature | Notes |
|---|---|---|
| `BlueprintServerHost` | `Copy, UploadBegin, UploadChunk, Paste, Progress, Clear` | The hook bodies. |
| `BlueprintSelector` | `Connected( target, canAccess )`, `Area( scene, box, connected, canAccess )`, `AreaBox( center, size, max )` | Area takes roots with an `Ownable` whose origin is in the box. Also follows joint components from either end (physics lists a joint only once it is built). Skips players, world, blocked objects. |
| `BlueprintBlocklist` | `IsBlocked( Component )`, `FindBlocked( GameObject )`, `FindBlocked( IEnumerable<GameObject> )` | The Duplicator's blocked component list, checked again on the host, including the legacy fogs and action graph components. `IActionComponent` is unavailable to scripts, so action graphs are matched by Sandbox's `SimpleActionComponent` base (every engine action component); a game's own compiled class implementing only the interface is not caught. |
| `BlueprintSanitizer` | `Prepare( JsonArray, Scene )` | New ids, internal references follow, outside references cleared. |
| `BlueprintPasteJob` | `new( scene, owner, data, placement, frozen, keepConstraints )`, `Prepare()`, `IsFinite()`, `FarthestFrom( point )` (infinity for a non-finite position), `LargestScale()`, `Discard()`, `Step( n )`, `RunToEnd()`, `Cancel()`, `Roots, Spawned, Total, IsDone, IsCancelled, Warmup` | One queued paste. `Step` waits for `Warmup` (building block models from `BuilderBuildQueue.Prewarm`) and cancels if it fails. |
| `BlueprintPasteDriver` | `static Start( scene, job, owner )`, `static StopAll( scene )`, `static Running( scene )`, `Tick()`, `IsRunning`, `OwnerId` | Host-only component that steps a job each tick (`Tick`, from `OnUpdate`), and cancels it once no connection has `OwnerId`. |
| `BlueprintConstraints` | `IsConstraintObject, Strip, Freeze, Defer, Release` | Paste options on read objects. |
| `BlueprintSpawnEvents` | `Allow( scene, spawner, at, player )`, `Spawned( ... )` | Sandbox's `ISpawnEvents` for pastes. |
| `BlueprintClip` | `Data, Spawner, IsReady, IsFailed` | A player's held blueprint on the host. |
| `BlueprintCallers` | `For( Connection )`, `Forget( Connection )`, `Prune()`, `Count()`, `Adopt( Guid, BlueprintCaller )` | Per-player host state (`BlueprintCaller`: `Clip, Upload, Job, LastPaste, LastCopy, LastUpload, IsPasting`). `Prune` runs on every copy, upload and paste: players who left lose their state and their running paste is cancelled. `Adopt` is for tests. |
| `BlueprintRefuse.Send` | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal (generated). |

## Client
| Name | Signature | Notes |
|---|---|---|
| `BlueprintBrowser` | `static BlueprintBrowser Build( Panel body, BlueprintTool tool )`, `ShowHolding()`, `HoldingText`, `SettingsSheet` | The browser sheet. Loads `blueprint/Client/BlueprintBrowser.scss`. Buttons are Sandbox's `UIButton`, icons `IconPanel`. Sandbox draws only the custom sheet for a tool that has one, so the browser ends with a `UISheet` (`SettingsSheet`) of the tool's `[Property]` rows, as Align's sheet does. Every label is a `"#blueprint.key"` token the engine resolves. Export copies a file's text to the clipboard; import saves pasted text. |
| `BlueprintNotice` | `static NoticePanel Show( string phrase )` | A notice on this machine only, from a phrase key (`".refuse."` keys show as refusals). Sandbox's local notices show text as given, so its label is switched back to resolving the phrase. Example: `BlueprintNotice.Show( "blueprint.refuse.missing" );` |
| `BlueprintGhost` | `Load( BlueprintData )`, `Draw( DebugOverlaySystem, Transform, Color )` | The tinted paste preview. |

## Refusal reason codes
`blueprint.refuse.` + `not_yours, no_target, unavailable, nothing_selected, too_many, too_big, too_large, bad_file,
bad_transfer, no_copy, loading, packages, too_many_packages, busy, server_busy, cooldown, copy_cooldown, upload_cooldown, too_far, original_off, no_origin, not_allowed, blocked,
empty, bad_name, exists, missing, not_empty`. Phrases are in `Assets/blueprint/blueprint.lang`.
