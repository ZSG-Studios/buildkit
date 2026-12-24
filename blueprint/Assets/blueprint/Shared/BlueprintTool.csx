using Sandbox.UI;

/// <summary>
/// Copy, save and paste whole contraptions. Secondary copies (connected or area), primary pastes the
/// held blueprint, reload lets it go. The browser sheet saves and loads blueprint files.
/// Every action is decided on the host through <see cref="BlueprintHost"/>. The owner's held blueprint,
/// uploads, download and ghost live in its <see cref="Clipboard"/>.
/// </summary>
[Title( "#blueprint.tool.name" )]
[Icon( "architecture" )]
[ClassName( "blueprint" )]
[Group( "#tool.group.building" )]
public sealed class BlueprintTool : ToolMode, ICustomSettingsSheet
{
	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#blueprint.tool.description";

	/// <summary>
	/// Copy everything in a box around the aim point instead of the aimed object and what's connected to it.
	/// </summary>
	[Property, Group( "#blueprint.group.copy" ), Title( "#blueprint.setting.area_select" ), Order( 0 )]
	[Description( "#blueprint.setting.area_select_tip" )]
	public bool AreaSelect { get; set; }

	/// <summary>
	/// The edge length of the area selection box.
	/// </summary>
	[Property, Group( "#blueprint.group.copy" ), Title( "#blueprint.setting.area_size" ), Range( 32, 4096 ), Step( 16 ), Order( 1 )]
	[Description( "#blueprint.setting.area_size_tip" )]
	public float AreaSize
	{
		get => areaEdge;
		set => areaEdge = ClampPlayerArea( value );
	}

	float areaEdge = 512f;

	// Limit player selections before the host hook. Server-authored copies retain their policy ceiling.
	public static float ClampPlayerArea( float edge ) => float.IsNaN( edge ) ? 32f : Math.Clamp( edge, 32f, 4096f );

	/// <summary>
	/// An area copy also takes everything connected to what's in the box.
	/// </summary>
	[Property, Group( "#blueprint.group.copy" ), Title( "#blueprint.setting.area_connected" ), Order( 2 )]
	[Description( "#blueprint.setting.area_connected_tip" )]
	public bool AreaConnected { get; set; } = true;

	/// <summary>
	/// Pasted bodies start frozen.
	/// </summary>
	[Property, Group( "#blueprint.group.paste" ), Title( "#blueprint.setting.frozen" ), Order( 10 )]
	[Description( "#blueprint.setting.frozen_tip" )]
	public bool PasteFrozen { get; set; } = true;

	/// <summary>
	/// Paste exactly where the blueprint was copied.
	/// </summary>
	[Property, Group( "#blueprint.group.paste" ), Title( "#blueprint.setting.original" ), Order( 11 )]
	[Description( "#blueprint.setting.original_tip" )]
	public bool PasteAtOriginal { get; set; }

	/// <summary>
	/// Keep welds, ropes and other constraints when pasting. Wires are always kept.
	/// </summary>
	[Property, Group( "#blueprint.group.paste" ), Title( "#blueprint.setting.constraints" ), Order( 12 )]
	[Description( "#blueprint.setting.constraints_tip" )]
	public bool KeepConstraints { get; set; } = true;

	/// <summary>
	/// Roots of the running paste already in the world. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int PasteDone { get; set; }

	/// <summary>
	/// Roots the running paste creates, or 0. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int PasteTotal { get; set; }

	/// <summary>
	/// Roots of the running copy serialized so far. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int CopyDone { get; set; }

	/// <summary>
	/// Roots the running copy serializes, or 0. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int CopyTotal { get; set; }

	/// <summary>
	/// The host's transfer chunk size, so uploads are cut to fit. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int TransferChunkChars { get; set; }

	/// <summary>
	/// The host's largest blueprint, in characters. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int TransferMaxChars { get; set; }

	/// <summary>
	/// The host's transfer rate per player, in characters per second (0 for none), so uploads are paced
	/// to it. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int TransferRate { get; set; }

	// Preview the host's box without rewriting a larger saved preset on a stricter server.
	[Sync( SyncFlags.FromHost )] public float HostAreaLimit { get; set; } = 4096f;

	public BBox PreviewArea( Vector3 center ) => BBox.FromPositionAndSize( center, Math.Min( AreaSize, HostAreaLimit ) );

	/// <summary>
	/// Whether the host allows pasting at the original position (its policy's AllowOriginalPosition),
	/// so the ghost and crosshair show a refusal before the player asks. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public bool HostAllowsOriginal { get; set; } = true;

	readonly BlueprintClipboard clipboard = new();
	readonly BlueprintPacer pacer = new();
	object previewWait;
	System.Threading.Tasks.Task previewTask;
	bool inPaste;
	int uploadId;
	bool uploadRefused;

	/// <summary>
	/// The owner's held blueprint, the uploads waiting for the host's answer, the download and the
	/// ghost. Empty on every other machine.
	/// </summary>
	public BlueprintClipboard Clipboard => clipboard;

	/// <summary>
	/// The blueprint this player holds, as JSON, or null. Only the owner has it.
	/// </summary>
	public string CopyText => clipboard.Data?.Text;

	/// <summary>
	/// How many root objects the held blueprint has, 0 when none is held.
	/// </summary>
	public int CopyCount => clipboard.Data?.Count ?? 0;

	bool Holding => clipboard.Data is not null;

	// Overrides, not RegisterAction: the engine keeps no delegate of ours, so a script reload breaks nothing.
	// Set where the actions would be registered, so nothing fires or shows before the tool has started.
	bool actions;

	protected override void OnStart()
	{
		base.OnStart();
		actions = !IsProxy;
		// Last: code after a load may still run in the old script generation.
		BlueprintExtenderLoader.Load();
	}

	public override string PrimaryAction => actions ? PrimaryHint() : null;

	public override string SecondaryAction => actions ? CopyHint() : null;

	public override string ReloadAction => actions && Holding && BlueprintGameItems.Allows( "blueprint" ) ? "#blueprint.hint.clear" : null;

	/// <summary>
	/// Builds the blueprint browser, with the tool's settings rows under it.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		if ( BlueprintGameItems.Allows( "blueprint" ) ) BlueprintBrowser.Build( body, this );
	}

	/// <summary>
	/// The paste progress ("3/40"), the copy progress ("12/500"), the download progress ("50%"), or how
	/// many objects the held blueprint has ("40"). Numbers only: the HUD shows status text as it is, and
	/// scripts can't translate words. The primary hint says "Pasting" while a paste runs, and the
	/// secondary hint "Copying" while a copy is being made.
	/// </summary>
	public override ToolStatus? Status
	{
		get
		{
			if ( !BlueprintGameItems.Allows( "blueprint" ) ) return null;
			if ( IsPasting ) return new ToolStatus( $"{PasteDone}/{PasteTotal}" );
			if ( IsCopying ) return new ToolStatus( $"{CopyDone}/{CopyTotal}" );

			var download = clipboard.Download;
			if ( download.IsActive ) return new ToolStatus( $"{(int)(download.Progress * 100)}%" );

			if ( Holding ) return new ToolStatus( CopyCount.ToString() );

			return null;
		}
	}

	/// <summary>
	/// Whether a paste of this player is still coming in.
	/// </summary>
	public bool IsPasting => PasteTotal > 0 && PasteDone < PasteTotal;

	/// <summary>
	/// Whether a copy for this player is still being made.
	/// </summary>
	public bool IsCopying => CopyTotal > 0 && CopyDone < CopyTotal;

	string PrimaryHint()
	{
		if ( !BlueprintGameItems.Allows( "blueprint" ) ) return null;
		if ( IsPasting ) return "#blueprint.hint.pasting";
		return Holding ? "#blueprint.hint.paste" : null;
	}

	string CopyHint()
	{
		if ( !BlueprintGameItems.Allows( "blueprint" ) ) return null;
		if ( IsCopying ) return "#blueprint.status.copying";
		return AreaSelect ? "#blueprint.hint.copy_area" : "#blueprint.hint.copy";
	}

	/// <summary>
	/// The crosshair is valid where the next primary or secondary would work.
	/// </summary>
	public override void OnControl()
	{
		if ( !BlueprintGameItems.Allows( "blueprint" ) )
		{
			IsValidState = false;
			return;
		}
		var select = TraceSelect();
		IsValidState = Holding ? CanPlace( select ) : CanCopy( select );

		base.OnControl();

		if ( !actions ) return;
		if ( Input.Pressed( "attack1" ) ) OnPaste();
		if ( Input.Pressed( "attack2" ) ) OnCopy();
		if ( Input.Pressed( "reload" ) ) OnClear();
	}

	bool CanCopy( SelectionPoint select )
	{
		if ( !select.IsValid() ) return false;

		// The host refuses someone else's object (not_yours), so the crosshair turns red on it too.
		return AreaSelect || (!select.IsWorld && !select.IsPlayer && OwnableExtensions.HasAccess( select.GameObject, Connection.Local ));
	}

	/// <summary>
	/// Whether a paste at <paramref name="select"/> (or at the original position, with that setting on)
	/// would be taken, as far as the owner can tell: a blueprint is held, no paste is running (the host
	/// refuses "busy"), and the host allows the original position when it is asked for.
	/// </summary>
	public bool CanPlace( SelectionPoint select )
	{
		var held = clipboard.Data;
		if ( held is null || IsPasting ) return false;
		if ( PasteAtOriginal ) return HostAllowsOriginal && held.Origin is not null;
		return select.IsValid();
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( !BlueprintGameItems.Allows( "blueprint" ) ) return;
		if ( Networking.IsHost ) ShareHostState();
		if ( IsProxy )
		{
			previewWait = null;
			previewTask = null;
			return;
		}

		PumpUpload( Time.Delta );
		var owner = Network.Owner ?? Connection.Local;
		if ( Holding && !clipboard.CanPreview( owner ) )
		{
			previewWait = null;
			previewTask = null;
			return;
		}
		DrawPreview();
		// A cancelled frame wait may never resume. A completed task cannot own the next hold.
		if ( clipboard.Ghost.NeedsModels && (previewWait is null || previewTask is null || previewTask.IsCompleted) )
		{
			previewWait = new object();
			previewTask = PreparePreview( previewWait, clipboard.Ghost.Revision, owner, Scene );
		}
	}

	protected override void OnDisabled()
	{
		previewWait = null;
		previewTask = null;
		base.OnDisabled();
	}

	// Only model loading waits. The accepted data, placement and controls remain live.
	async System.Threading.Tasks.Task PreparePreview( object ticket, int revision, Connection owner, Scene scene )
	{
		await Task.Frame();
		if ( !this.IsValid() || previewWait != ticket ) return;
		previewWait = null;
		previewTask = null;
		if ( !BlueprintGameItems.Allows( "blueprint" ) || !Active || GameObject.IsDestroyed || !scene.IsValid() || scene.IsDestroyed ||
			Scene != scene || IsProxy || (Network.Owner ?? Connection.Local) != owner ||
			!clipboard.CanPreview( owner ) ) return;
		clipboard.Ghost.Prepare( revision );
	}

	/// <summary>
	/// Host only: mirrors the host's limits and the owner's paste progress onto the synced properties.
	/// Runs every frame on the host.
	/// </summary>
	public void ShareHostState()
	{
		var policy = BlueprintPolicy.Current();
		if ( TransferChunkChars != policy.ChunkChars ) TransferChunkChars = policy.ChunkChars;
		if ( TransferMaxChars != policy.MaxChars ) TransferMaxChars = policy.MaxChars;
		var rate = policy.TransferCharsPerSecond > 0 ? policy.TransferCharsPerSecond : -1;
		if ( TransferRate != rate ) TransferRate = rate;
		if ( HostAllowsOriginal != policy.AllowOriginalPosition ) HostAllowsOriginal = policy.AllowOriginalPosition;
		var limit = float.IsNaN( policy.MaxAreaSize ) ? 4096f : Math.Clamp( policy.MaxAreaSize, 1f, 4096f );
		if ( HostAreaLimit != limit ) HostAreaLimit = limit;

		var owner = Network.Owner ?? Connection.Local;
		BlueprintResult state = null;
		if ( owner is not null ) state = BlueprintHost.Hooks().Progress( owner );
		var total = 0;
		var done = 0;
		var copyTotal = 0;
		var copyDone = 0;
		if ( state is not null && !state.Done )
		{
			if ( state.Copying )
			{
				copyTotal = state.Total;
				copyDone = state.Count;
			}
			else
			{
				total = state.Total;
				done = state.Count;
			}
		}

		if ( PasteTotal != total ) PasteTotal = total;
		if ( PasteDone != done ) PasteDone = done;
		if ( CopyTotal != copyTotal ) CopyTotal = copyTotal;
		if ( CopyDone != copyDone ) CopyDone = copyDone;
	}

	void DrawPreview()
	{
		var select = TraceSelect();

		if ( AreaSelect && select.IsValid() )
			DebugOverlay.Box( PreviewArea( select.WorldPosition() ), BlueprintLook.Accent );

		var held = clipboard.Data;
		if ( held is null ) return;

		if ( PasteAtOriginal )
		{
			if ( held.Origin is { } origin ) clipboard.Ghost.Draw( DebugOverlay, origin, BlueprintLook.Ghost( IsValidState ) );
			return;
		}

		if ( !select.IsValid() ) return;
		var at = BlueprintPlacement.OnSurface( select.WorldPosition(), EyeYaw(), held.Bounds );
		clipboard.Ghost.Draw( DebugOverlay, at, BlueprintLook.Ghost( IsValidState ) );
	}

	float EyeYaw() => Player.IsValid() ? Player.EyeTransform.Rotation.Angles().yaw : 0f;

	/// <summary>
	/// Uploads <paramref name="text"/> to the host to become this player's blueprint. It is held (and
	/// shown as the ghost) once the host accepts it; a refused upload keeps the blueprint held before.
	/// Owner only. Returns null, or a refusal reason code without changing anything.
	/// </summary>
	public string Use( string text )
	{
		if ( !BlueprintGameItems.Allows( "blueprint" ) ) return "blueprint.refuse.not_allowed";
		if ( IsProxy ) return "blueprint.refuse.unavailable";

		var data = BlueprintData.Read( text );
		if ( data is null || data.Count == 0 ) return "blueprint.refuse.bad_file";

		var maxChars = TransferMaxChars > 0 ? TransferMaxChars : BlueprintPolicy.Current().MaxChars;
		if ( text.Length > maxChars ) return "blueprint.refuse.too_big";

		var id = clipboard.BeginUpload( data );

		var chunkChars = TransferChunkChars > 0 ? TransferChunkChars : BlueprintPolicy.Current().ChunkChars;
		// A local host can refuse synchronously. Arm the matching pacer before its reply.
		pacer.Start( id, text, chunkChars, UploadRate() );
		StartUpload( id, text.Length, pacer.Count );

		// The chunks go at the host's rate: what the first burst allows now, the rest from OnUpdate.
		PumpUpload( 0 );
		return null;
	}

	// The host's per-player rate: -1 from the host means no limit, 0 that it hasn't said yet.
	double UploadRate()
	{
		if ( TransferRate < 0 ) return 0;
		return TransferRate > 0 ? TransferRate : BlueprintPolicy.Current().TransferCharsPerSecond;
	}

	/// <summary>
	/// Sends the upload chunks <paramref name="seconds"/> more of the host's rate allow. Runs every
	/// frame on the owner; true while an upload is still going.
	/// </summary>
	public bool PumpUpload( double seconds )
	{
		if ( !pacer.IsActive ) return false;

		var id = pacer.Id;
		foreach ( var chunk in pacer.Take( seconds ) )
		{
			if ( pacer.Id != id || pacer.Count == 0 ) break;
			SendUploadChunk( id, chunk.Index, chunk.Text );
		}

		return pacer.IsActive;
	}

	/// <summary>
	/// The owner's upload still going out, if any.
	/// </summary>
	public BlueprintPacer Upload => pacer;

	void OnCopy()
	{
		var select = TraceSelect();
		if ( !CanCopy( select ) ) return;

		RequestCopy( select, EyeYaw(), AreaSelect, AreaSize, AreaConnected );
	}

	/// <summary>
	/// Starts a copy on the host, which makes it in its Copy lane and then sends the blueprint back to
	/// the owner in chunks. The answer only says it started; the progress goes out through the synced
	/// CopyDone and CopyTotal.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestCopy( SelectionPoint point, float yaw, bool area, float areaSize, bool areaConnected )
	{
		if ( !BlueprintGameItems.Allows( "blueprint" ) || !FireToolAction( ToolInput.Secondary ) ) return;

		var caller = Rpc.Caller;
		if ( !point.IsValid() )
		{
			BlueprintOnce.Refuse( caller, "blueprint.refuse.no_target" );
			return;
		}

		if ( !area && !CanTarget( point ) )
		{
			BlueprintOnce.Refuse( caller, "blueprint.refuse.not_yours" );
			return;
		}

		var result = BlueprintHost.Hooks().Copy( new BlueprintSelection
		{
			Caller = caller,
			Player = Player,
			Target = point.GameObject,
			Point = point.WorldPosition(),
			Yaw = yaw,
			Area = area,
			AreaSize = ClampPlayerArea( areaSize ),
			AreaConnected = areaConnected,
			Send = ( BlueprintChunk chunk ) => DeliverDownload( chunk )
		} );

		if ( result.Refused )
		{
			BlueprintOnce.Refuse( caller, result.Reason );
			return;
		}

		FirePostToolAction( ToolInput.Secondary );
	}

	// The host sends a queued copy chunk by chunk, at its transfer rate. False once this tool is gone,
	// which drops the rest.
	bool DeliverDownload( BlueprintChunk chunk )
	{
		if ( !this.IsValid() || chunk is null ) return false;

		ReceiveDownload( chunk.Index, chunk.Count, chunk.Length, chunk.Text );
		return true;
	}

	/// <summary>
	/// One chunk of a blueprint the host copied for this player.
	/// </summary>
	[Rpc.Owner( NetFlags.HostOnly )]
	void ReceiveDownload( int index, int count, int length, string chunk )
	{
		var maxChars = Math.Max( TransferMaxChars, BlueprintPolicy.Current().MaxChars );
		var refused = clipboard.Receive( index, count, length, chunk, maxChars );
		if ( refused is not null )
			BlueprintNotice.Show( refused );
	}

	/// <summary>
	/// Starts upload <paramref name="id"/> of this player's blueprint to the host, replacing one still
	/// coming in. The id only pairs the host's answer with the upload; nothing else trusts it.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void StartUpload( int id, int length, int count )
	{
		uploadId = id;
		uploadRefused = false;

		var result = BlueprintHost.Hooks().UploadBegin( Rpc.Caller, length, count );
		if ( result.Refused ) RefuseUpload( Rpc.Caller, result.Reason );
	}

	/// <summary>
	/// One chunk of upload <paramref name="id"/>. Chunks of another upload, or of one already refused,
	/// are dropped. The host tells the player once it's ready to paste.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void SendUploadChunk( int id, int index, string chunk )
	{
		if ( id != uploadId || uploadRefused ) return;

		var result = BlueprintHost.Hooks().UploadChunk( Rpc.Caller, index, chunk );
		if ( result.Refused )
		{
			RefuseUpload( Rpc.Caller, result.Reason );
			return;
		}

		if ( result.Done )
		{
			Notices.SendLocalizedNotice( Rpc.Caller, "check_circle", BlueprintLook.Accent, "#blueprint.loaded",
				new Dictionary<string, string> { { "count", result.Count.ToString() } }, 3 );
			UploadSettled( uploadId, true );
		}
	}

	// One line per failed upload, not one per chunk.
	void RefuseUpload( Connection caller, string reason )
	{
		uploadRefused = true;
		BlueprintOnce.Refuse( caller, reason );
		UploadSettled( uploadId, false );
	}

	/// <summary>
	/// The host took (or refused) upload <paramref name="id"/>: hold that one, or keep what was held
	/// before. An answer to an upload the owner already let go of (cleared) changes nothing.
	/// </summary>
	[Rpc.Owner( NetFlags.HostOnly )]
	void UploadSettled( int id, bool accepted )
	{
		clipboard.Settle( id, accepted );

		// A refused upload stops sending the rest of its chunks.
		if ( !accepted && pacer.Id == id ) pacer.Stop();
	}

	void OnPaste()
	{
		var select = TraceSelect();
		if ( !CanPlace( select ) ) return;

		RequestPaste( select, EyeYaw(), PasteFrozen, PasteAtOriginal, KeepConstraints );
	}

	/// <summary>
	/// Starts a queued paste of this player's blueprint on the host.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void RequestPaste( SelectionPoint point, float yaw, bool frozen, bool original, bool constraints )
	{
		if ( !BlueprintGameItems.Allows( "blueprint" ) || !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		inPaste = true;
		BlueprintResult result;
		try
		{
			result = BlueprintHost.Hooks().Paste( new BlueprintPasteRequest
			{
				Caller = caller,
				Player = Player,
				Point = point.IsValid() ? point.WorldPosition() : null,
				Yaw = yaw,
				Frozen = frozen,
				AtOriginal = original,
				KeepConstraints = constraints,
				OnCreated = ( List<GameObject> roots ) => TrackPaste( roots ),
				OnUndo = ( GameObject undo ) => AddPasteUndo( undo )
			} );
		}
		finally
		{
			inPaste = false;
		}

		if ( result.Refused )
		{
			BlueprintOnce.Refuse( caller, result.Reason );
			return;
		}

		FirePostToolAction( ToolInput.Primary );
	}

	// Roots reported while the request runs count as created by this action
	// (IToolActionEvents.PostActionData.CreatedObjects) when FirePostToolAction runs. Blueprint's host never
	// reads a paste in its request (it is read on later steps, after the action was posted), so a paste
	// reports nothing here; host games see its roots through ISpawnEvents once it is read.
	void TrackPaste( List<GameObject> roots )
	{
		if ( inPaste ) Track( roots.ToArray() );
	}

	// One undo entry, and so one undo-history update to the owner, per paste: the host hands over the
	// root itself or a bundle that removes every root. False when there's no player to hold the entry
	// any more (a paste that waited in line, read after its player died or put the toolgun away): the
	// host then drops the paste rather than leave objects nobody can undo.
	bool AddPasteUndo( GameObject undo )
	{
		if ( !this.IsValid() || !Player.IsValid() || !undo.IsValid() ) return false;

		AddUndoObject( undo, "#blueprint.undo.paste" );
		return true;
	}

	void OnClear()
	{
		if ( !Holding ) return;

		pacer.Stop();
		clipboard.Clear();
		RequestClear();
	}

	/// <summary>
	/// Drops this player's blueprint on the host.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestClear()
	{
		BlueprintHost.Hooks().Clear( Rpc.Caller );
	}
}
