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
          -> BlueprintSelector -> DuplicationData.CreateFromObjects -> host keeps a BlueprintClip
          -> ReceiveDownload [Rpc.Owner HostOnly] x chunks -> owner holds the JSON (ghost, save)
Load:     browser -> BlueprintLibrary.Load -> BlueprintTool.Use (pending) -> StartUpload + SendUploadChunk
          x chunks [Rpc.Host OwnerOnly] -> Hooks().UploadBegin / UploadChunk -> BlueprintAssembler -> BlueprintClip
          -> UploadSettled [Rpc.Owner HostOnly]: the owner holds it only if the host accepted it
Paste:    owner primary -> RequestPaste [Rpc.Host OwnerOnly] -> FireToolAction -> Hooks().Paste
          -> policy checks -> ISpawnEvents.OnSpawn (Sandbox limits, BuilderPolicy) -> BlueprintPasteJob.Prepare
          (sanitize, read switched off with scripts disabled, a NaN/infinite transform refuses, blocklist,
          strip/freeze, owner) -> IsFinite -> reach check on every object read (FarthestFrom) -> scale check
          (LargestScale <= MaxScale) -> building block warm-up -> Track + one undo entry
          -> ISpawnEvents.OnPostSpawn -> FirePostToolAction (CreatedObjects = the roots)
          -> BlueprintPasteDriver steps PastePerTick roots per tick, cancelling the paste once its player left
```

Every distance and scale check is written so NaN fails it (`!(d <= max)`, not `d > max`), and
`BlueprintData.Read` rejects non-finite bounds or origins.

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
| `BlueprintTool.AreaSelect` | `[Property] bool` | Copy an area box instead of the aimed object and what's connected. |
| `BlueprintTool.AreaSize` | `[Property] float` (16..4096) | Edge of the area box; the host clamps to `BlueprintPolicy.MaxAreaSize`. |
| `BlueprintTool.AreaConnected` | `[Property] bool` | Area copies also take what's connected. |
| `BlueprintTool.PasteFrozen` / `PasteAtOriginal` / `KeepConstraints` | `[Property] bool` | Paste options. |
| `BlueprintTool.PasteDone` / `PasteTotal` | `[Sync( FromHost )] int` | Running paste progress for the status line. |
| `BlueprintTool.TransferChunkChars` / `TransferMaxChars` | `[Sync( FromHost )] int` | The host's transfer limits, mirrored for uploads. |
| `BlueprintTool.CopyText` / `CopyCount` | `string` / `int` | The owner's held blueprint (null and 0 elsewhere). |
| `BlueprintTool.Use` | `string Use( string json )` | Owner: upload a blueprint; it is held once the host accepts it (a refused upload keeps the previous one). Returns null or a reason code. Example: `tool.Use( library.Load( "", "car" ) )`. |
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
| `BlueprintPolicy.Current()` | `BlueprintPolicy` | Limits: `MaxObjects` 500 (roots), `MaxTotalObjects` 5000 (roots and every child), `MaxCopyDistance` 8192 (area copy centre), `MaxChars` 8M, `ChunkChars` 16k, `PastePerTick` 4, `MaxAreaSize` 4096, `MaxPasteDistance` 8192 (aim point and every pasted object), `MaxScale` 100 (largest world scale axis of any pasted object), `PasteCooldown` 1 s, `AllowOriginalPosition`, `Allow( Connection ) -> reason`, `MaxChunks`, `Reset()`. Example: `BlueprintPolicy.Current().MaxObjects = 200;` |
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
| `BlueprintPasteDriver` | `static Start( scene, job, owner )`, `static StopAll( scene )`, `Tick()`, `OwnerId` | Host-only component that steps a job each tick (`Tick`, from `OnUpdate`), and cancels it once no connection has `OwnerId`. |
| `BlueprintConstraints` | `IsConstraintObject, Strip, Freeze, Defer, Release` | Paste options on read objects. |
| `BlueprintSpawnEvents` | `Allow( scene, spawner, at, player )`, `Spawned( ... )` | Sandbox's `ISpawnEvents` for pastes. |
| `BlueprintClip` | `Data, Spawner, IsReady, IsFailed` | A player's held blueprint on the host. |
| `BlueprintCallers` | `For( Connection )`, `Forget( Connection )`, `Prune()`, `Count()`, `Adopt( Guid, BlueprintCaller )` | Per-player host state (`BlueprintCaller`: `Clip, Upload, Job, LastPaste, IsPasting`). `Prune` runs on every copy, upload and paste: players who left lose their state and their running paste is cancelled. `Adopt` is for tests. |
| `BlueprintRefuse.Send` | `Send( Connection player, string reason, Dictionary<string,string> tokens = null )` | One-line refusal (generated). |

## Client
| Name | Signature | Notes |
|---|---|---|
| `BlueprintBrowser` | `static Build( Panel body, BlueprintTool tool )` | The browser sheet. Loads `blueprint/Client/BlueprintBrowser.scss`. Export copies a file's text to the clipboard; import saves pasted text. |
| `BlueprintClipboard` (Client) | `static For( BlueprintTool )`, `Hold( BlueprintData )`, `Pending`, `Settle( accepted )`, `Receive( index, count, length, chunk, maxChars )`, `Data, Download, Ghost` | The owner's held blueprint, download and ghost. Kept out of the tool's member signatures so script files can be reloaded. It holds owner state, not only presentation, but stays in `Client/` with `BlueprintGhost`: script files unload in path order, and a file naming `BlueprintAssembler`/`BlueprintData` in its signatures must unload before them, which `Client/` sorts ahead of `Shared/`. Client scripts ship to every machine, host included. |
| `BlueprintGhost` | `Load( BlueprintData )`, `Draw( DebugOverlaySystem, Transform, Color )` | The tinted paste preview. |

## Refusal reason codes
`blueprint.refuse.` + `not_yours, no_target, unavailable, nothing_selected, too_many, too_big, too_large, bad_file,
bad_transfer, no_copy, loading, packages, busy, cooldown, too_far, original_off, no_origin, not_allowed, blocked,
empty, bad_name, exists, missing, not_empty`. Phrases are in `Assets/blueprint/blueprint.lang`.
