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
	public bool AreaSelect { get; set; }

	/// <summary>
	/// The edge length of the area selection box.
	/// </summary>
	[Property, Group( "#blueprint.group.copy" ), Title( "#blueprint.setting.area_size" ), Range( 16, 4096 ), Step( 16 ), Order( 1 )]
	public float AreaSize { get; set; } = 512f;

	/// <summary>
	/// An area copy also takes everything connected to what's in the box.
	/// </summary>
	[Property, Group( "#blueprint.group.copy" ), Title( "#blueprint.setting.area_connected" ), Order( 2 )]
	public bool AreaConnected { get; set; } = true;

	/// <summary>
	/// Pasted bodies start frozen.
	/// </summary>
	[Property, Group( "#blueprint.group.paste" ), Title( "#blueprint.setting.frozen" ), Order( 10 )]
	public bool PasteFrozen { get; set; } = true;

	/// <summary>
	/// Paste exactly where the blueprint was copied.
	/// </summary>
	[Property, Group( "#blueprint.group.paste" ), Title( "#blueprint.setting.original" ), Order( 11 )]
	public bool PasteAtOriginal { get; set; }

	/// <summary>
	/// Keep welds, ropes and other constraints when pasting. Wires are always kept.
	/// </summary>
	[Property, Group( "#blueprint.group.paste" ), Title( "#blueprint.setting.constraints" ), Order( 12 )]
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
	/// The host's transfer chunk size, so uploads are cut to fit. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int TransferChunkChars { get; set; }

	/// <summary>
	/// The host's largest blueprint, in characters. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )] public int TransferMaxChars { get; set; }

	readonly BlueprintClipboard clipboard = new();
	int undoGroup;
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

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => PrimaryHint(), OnPaste );
		RegisterAction( ToolInput.Secondary, () => AreaSelect ? "#blueprint.hint.copy_area" : "#blueprint.hint.copy", OnCopy );
		RegisterAction( ToolInput.Reload, () => Holding ? "#blueprint.hint.clear" : null, OnClear );
	}

	/// <summary>
	/// Builds the blueprint browser, with the tool's settings rows under it.
	/// </summary>
	public void BuildSettingsSheet( Panel body ) => BlueprintBrowser.Build( body, this );

	/// <summary>
	/// The paste progress ("3/40"), the download progress ("50%"), or how many objects the held
	/// blueprint has ("40"). Numbers only: the HUD shows status text as it is, and scripts can't
	/// translate words. The primary hint says "Pasting" while a paste runs.
	/// </summary>
	public override ToolStatus? Status
	{
		get
		{
			if ( IsPasting ) return new ToolStatus( $"{PasteDone}/{PasteTotal}" );

			var download = clipboard.Download;
			if ( download.IsActive ) return new ToolStatus( $"{(int)(download.Progress * 100)}%" );

			if ( Holding ) return new ToolStatus( CopyCount.ToString() );

			return null;
		}
	}

	bool IsPasting => PasteTotal > 0 && PasteDone < PasteTotal;

	string PrimaryHint()
	{
		if ( IsPasting ) return "#blueprint.hint.pasting";
		return Holding ? "#blueprint.hint.paste" : null;
	}

	/// <summary>
	/// The crosshair is valid where the next primary or secondary would work.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = Holding ? CanPlace( select ) : CanCopy( select );

		base.OnControl();
	}

	bool CanCopy( SelectionPoint select )
	{
		if ( !select.IsValid() ) return false;

		// The host refuses someone else's object (not_yours), so the crosshair turns red on it too.
		return AreaSelect || (!select.IsWorld && !select.IsPlayer && OwnableExtensions.HasAccess( select.GameObject, Connection.Local ));
	}

	bool CanPlace( SelectionPoint select )
	{
		var held = clipboard.Data;
		if ( held is null ) return false;
		return PasteAtOriginal ? held.Origin is not null : select.IsValid();
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( Networking.IsHost ) ShareHostState();
		if ( IsProxy ) return;

		DrawPreview();
	}

	void ShareHostState()
	{
		var policy = BlueprintPolicy.Current();
		if ( TransferChunkChars != policy.ChunkChars ) TransferChunkChars = policy.ChunkChars;
		if ( TransferMaxChars != policy.MaxChars ) TransferMaxChars = policy.MaxChars;

		var progress = BlueprintHost.Hooks().Progress;
		var owner = Network.Owner ?? Connection.Local;
		var state = progress is null || owner is null ? null : progress( owner );
		var total = state is null || state.Done ? 0 : state.Total;
		var done = state is null || state.Done ? 0 : state.Count;
		if ( PasteTotal != total ) PasteTotal = total;
		if ( PasteDone != done ) PasteDone = done;
	}

	void DrawPreview()
	{
		var select = TraceSelect();

		if ( AreaSelect && select.IsValid() )
			DebugOverlay.Box( BBox.FromPositionAndSize( select.WorldPosition(), AreaSize ), BlueprintLook.Accent );

		var held = clipboard.Data;
		if ( held is null ) return;

		if ( PasteAtOriginal )
		{
			if ( held.Origin is { } origin ) clipboard.Ghost.Draw( DebugOverlay, origin, BlueprintLook.Ghost( true ) );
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
		if ( IsProxy ) return "blueprint.refuse.unavailable";

		var data = BlueprintData.Read( text );
		if ( data is null || data.Count == 0 ) return "blueprint.refuse.bad_file";

		var maxChars = TransferMaxChars > 0 ? TransferMaxChars : BlueprintPolicy.Current().MaxChars;
		if ( text.Length > maxChars ) return "blueprint.refuse.too_big";

		var id = clipboard.BeginUpload( data );

		var chunkChars = TransferChunkChars > 0 ? TransferChunkChars : BlueprintPolicy.Current().ChunkChars;
		var chunks = BlueprintChunks.Split( text, chunkChars );
		StartUpload( id, text.Length, chunks.Count );
		for ( var i = 0; i < chunks.Count; i++ )
			SendUploadChunk( id, i, chunks[i] );

		return null;
	}

	void OnCopy()
	{
		var select = TraceSelect();
		if ( !CanCopy( select ) ) return;

		RequestCopy( select, EyeYaw(), AreaSelect, AreaSize, AreaConnected );
	}

	/// <summary>
	/// Copies on the host, which sends the blueprint back to the owner in chunks.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestCopy( SelectionPoint point, float yaw, bool area, float areaSize, bool areaConnected )
	{
		if ( !FireToolAction( ToolInput.Secondary ) ) return;

		var caller = Rpc.Caller;
		if ( !point.IsValid() )
		{
			BlueprintRefuse.Send( caller, "blueprint.refuse.no_target" );
			return;
		}

		if ( !area && !CanTarget( point ) )
		{
			BlueprintRefuse.Send( caller, "blueprint.refuse.not_yours" );
			return;
		}

		var hook = BlueprintHost.Hooks().Copy;
		var result = hook is null ? BlueprintResult.Refuse( "blueprint.refuse.unavailable" ) : hook( new BlueprintSelection
		{
			Caller = caller,
			Player = Player,
			Target = point.GameObject,
			Point = point.WorldPosition(),
			Yaw = yaw,
			Area = area,
			AreaSize = areaSize,
			AreaConnected = areaConnected
		} );

		if ( result.Refused )
		{
			BlueprintRefuse.Send( caller, result.Reason );
			return;
		}

		var chunks = BlueprintChunks.Split( result.Text, BlueprintPolicy.Current().ChunkChars );
		for ( var i = 0; i < chunks.Count; i++ )
			ReceiveDownload( i, chunks.Count, result.Text.Length, chunks[i] );

		FirePostToolAction( ToolInput.Secondary );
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

		var hook = BlueprintHost.Hooks().UploadBegin;
		var result = hook is null ? BlueprintResult.Refuse( "blueprint.refuse.unavailable" ) : hook( Rpc.Caller, length, count );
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

		var hook = BlueprintHost.Hooks().UploadChunk;
		var result = hook is null ? BlueprintResult.Refuse( "blueprint.refuse.unavailable" ) : hook( Rpc.Caller, index, chunk );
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
		BlueprintRefuse.Send( caller, reason );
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
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		var hook = BlueprintHost.Hooks().Paste;
		var result = hook is null ? BlueprintResult.Refuse( "blueprint.refuse.unavailable" ) : hook( new BlueprintPasteRequest
		{
			Caller = caller,
			Player = Player,
			Point = point.IsValid() ? point.WorldPosition() : null,
			Yaw = yaw,
			Frozen = frozen,
			AtOriginal = original,
			KeepConstraints = constraints,
			OnCreated = ( List<GameObject> roots ) => AddPasteUndo( roots )
		} );

		if ( result.Refused )
		{
			BlueprintRefuse.Send( caller, result.Reason );
			return;
		}

		FirePostToolAction( ToolInput.Primary );
	}

	// Every root of one paste goes into one undo entry, and is reported as created by this action
	// (IToolActionEvents.PostActionData.CreatedObjects) when FirePostToolAction runs.
	void AddPasteUndo( List<GameObject> roots )
	{
		Track( roots.ToArray() );
		undoGroup++;
		foreach ( var go in roots )
			AddUndoObject( go, "#blueprint.undo.paste", undoGroup );
	}

	void OnClear()
	{
		if ( !Holding ) return;

		clipboard.Clear();
		RequestClear();
	}

	/// <summary>
	/// Drops this player's blueprint on the host.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestClear()
	{
		BlueprintHost.Hooks().Clear?.Invoke( Rpc.Caller );
	}
}
