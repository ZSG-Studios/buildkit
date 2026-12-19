using Sandbox.UI;

/// <summary>
/// Copy, save and paste whole contraptions. Secondary copies (connected or area), primary pastes the
/// held blueprint, reload lets it go. The browser sheet saves and loads blueprint files.
/// Every action is decided on the host through <see cref="BlueprintHost"/>.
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
	/// How a copy chooses its objects.
	/// </summary>
	[Property, Group( "#blueprint.group.copy" ), Title( "#blueprint.setting.select_mode" )]
	public BlueprintSelectMode SelectMode { get; set; } = BlueprintSelectMode.Connected;

	/// <summary>
	/// The edge length of the area selection box.
	/// </summary>
	[Property, Group( "#blueprint.group.copy" ), Title( "#blueprint.setting.area_size" ), Range( 16, 4096 ), Step( 16 )]
	public float AreaSize { get; set; } = 512f;

	/// <summary>
	/// An area copy also takes everything connected to what's in the box.
	/// </summary>
	[Property, Group( "#blueprint.group.copy" ), Title( "#blueprint.setting.area_connected" )]
	public bool AreaConnected { get; set; } = true;

	/// <summary>
	/// Pasted bodies start frozen.
	/// </summary>
	[Property, Group( "#blueprint.group.paste" ), Title( "#blueprint.setting.frozen" )]
	public bool PasteFrozen { get; set; } = true;

	/// <summary>
	/// Paste exactly where the blueprint was copied.
	/// </summary>
	[Property, Group( "#blueprint.group.paste" ), Title( "#blueprint.setting.original" )]
	public bool PasteAtOriginal { get; set; }

	/// <summary>
	/// Keep welds, ropes and other constraints when pasting. Wires are always kept.
	/// </summary>
	[Property, Group( "#blueprint.group.paste" ), Title( "#blueprint.setting.constraints" )]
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

	readonly BlueprintAssembler download = new();
	readonly BlueprintGhost ghost = new();
	BlueprintData copy;
	int undoGroup;
	bool uploadRefused;

	/// <summary>
	/// The blueprint this player holds, as JSON, or null. Only the owner has it.
	/// </summary>
	public string CopyText => copy?.Text;

	/// <summary>
	/// The blueprint this player holds, or null. Only the owner has it.
	/// </summary>
	public BlueprintData Copy => copy;

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => copy is null ? null : "#blueprint.hint.paste", OnPaste );
		RegisterAction( ToolInput.Secondary, () => SelectMode == BlueprintSelectMode.Area ? "#blueprint.hint.copy_area" : "#blueprint.hint.copy", OnCopy );
		RegisterAction( ToolInput.Reload, () => copy is null ? null : "#blueprint.hint.clear", OnClear );
	}

	/// <summary>
	/// Builds the blueprint browser.
	/// </summary>
	public void BuildSettingsSheet( Panel body ) => BlueprintBrowser.Build( body, this );

	/// <summary>
	/// The paste progress, or how many objects the held blueprint has.
	/// </summary>
	public override ToolStatus? Status
	{
		get
		{
			if ( PasteTotal > 0 && PasteDone < PasteTotal )
				return new ToolStatus( Phrase( "blueprint.status.pasting", "done", PasteDone, "total", PasteTotal ) );

			if ( download.IsActive )
				return new ToolStatus( Phrase( "blueprint.status.receiving", "percent", (int)(download.Progress * 100), "total", 100 ) );

			if ( copy is not null )
				return new ToolStatus( Phrase( "blueprint.status.holding", "count", copy.Count, "total", copy.Count ) );

			return null;
		}
	}

	static string Phrase( string key, string a, int aValue, string b, int bValue )
		=> Game.Language.GetPhrase( key, new() { { a, aValue.ToString() }, { b, bValue.ToString() } } );

	/// <summary>
	/// The crosshair is valid where the next primary or secondary would work.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = copy is not null ? CanPlace( select ) : CanCopy( select );

		base.OnControl();
	}

	bool CanCopy( SelectionPoint select )
	{
		if ( !select.IsValid() ) return false;
		return SelectMode == BlueprintSelectMode.Area || (!select.IsWorld && !select.IsPlayer);
	}

	bool CanPlace( SelectionPoint select ) => PasteAtOriginal ? copy.Origin is not null : select.IsValid();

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

		if ( SelectMode == BlueprintSelectMode.Area && select.IsValid() )
			DebugOverlay.Box( BBox.FromPositionAndSize( select.WorldPosition(), AreaSize ), BlueprintLook.Accent );

		if ( copy is null ) return;

		if ( PasteAtOriginal )
		{
			if ( copy.Origin is { } origin ) ghost.Draw( DebugOverlay, origin, BlueprintLook.Ghost( true ) );
			return;
		}

		if ( !select.IsValid() ) return;
		ghost.Draw( DebugOverlay, BlueprintPlacement.OnSurface( select.WorldPosition(), EyeYaw(), copy.Bounds ), BlueprintLook.Ghost( IsValidState ) );
	}

	float EyeYaw() => Player.IsValid() ? Player.EyeTransform.Rotation.Angles().yaw : 0f;

	/// <summary>
	/// Makes <paramref name="text"/> this player's blueprint: shows it as the ghost and uploads it to the host.
	/// Owner only. Returns null, or a refusal reason code without changing anything.
	/// </summary>
	public string Use( string text )
	{
		if ( IsProxy ) return "blueprint.refuse.unavailable";

		var data = BlueprintData.Read( text );
		if ( data is null || data.Count == 0 ) return "blueprint.refuse.bad_file";

		var maxChars = TransferMaxChars > 0 ? TransferMaxChars : BlueprintPolicy.Current().MaxChars;
		if ( text.Length > maxChars ) return "blueprint.refuse.too_big";

		SetCopy( data );

		var chunks = BlueprintChunks.Split( text, ChunkChars() );
		StartUpload( text.Length, chunks.Count );
		for ( var i = 0; i < chunks.Count; i++ )
			SendUploadChunk( i, chunks[i] );

		return null;
	}

	int ChunkChars() => TransferChunkChars > 0 ? TransferChunkChars : BlueprintPolicy.Current().ChunkChars;

	void SetCopy( BlueprintData data )
	{
		copy = data;
		ghost.Load( data );
	}

	void OnCopy()
	{
		var select = TraceSelect();
		if ( !CanCopy( select ) ) return;

		RequestCopy( select, EyeYaw(), SelectMode == BlueprintSelectMode.Area, AreaSize, AreaConnected );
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
		var result = hook is null ? BlueprintResult.Refuse( "blueprint.refuse.unavailable" ) : hook( new BlueprintCopyRequest
		{
			Caller = caller,
			Target = point.GameObject,
			Point = point.WorldPosition(),
			Yaw = yaw,
			Mode = area ? BlueprintSelectMode.Area : BlueprintSelectMode.Connected,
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
		// Every chunk but the last is full, so the first one says the host's chunk size.
		if ( index == 0 )
		{
			var maxChars = Math.Max( TransferMaxChars, BlueprintPolicy.Current().MaxChars );
			var reason = download.Begin( length, count, maxChars, chunk?.Length ?? 0 );
			if ( reason is not null )
			{
				Notices.AddNotice( "block", BlueprintLook.Invalid, Game.Language.GetPhrase( reason ), 3 );
				return;
			}
		}

		if ( !download.IsActive ) return;
		if ( download.Add( index, chunk ) is { } refused )
		{
			Notices.AddNotice( "block", BlueprintLook.Invalid, Game.Language.GetPhrase( refused ), 3 );
			return;
		}

		if ( !download.IsComplete ) return;

		var data = BlueprintData.Read( download.Text() );
		download.Reset();
		if ( data is not null ) SetCopy( data );
	}

	/// <summary>
	/// Starts an upload of this player's blueprint to the host.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void StartUpload( int length, int count )
	{
		uploadRefused = false;

		var hook = BlueprintHost.Hooks().UploadBegin;
		var result = hook is null ? BlueprintResult.Refuse( "blueprint.refuse.unavailable" ) : hook( Rpc.Caller, length, count );
		if ( result.Refused ) RefuseUpload( Rpc.Caller, result.Reason );
	}

	/// <summary>
	/// One chunk of an upload. The host tells the player once it's ready to paste.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void SendUploadChunk( int index, string chunk )
	{
		if ( uploadRefused ) return;

		var hook = BlueprintHost.Hooks().UploadChunk;
		var result = hook is null ? BlueprintResult.Refuse( "blueprint.refuse.unavailable" ) : hook( Rpc.Caller, index, chunk );
		if ( result.Refused )
		{
			RefuseUpload( Rpc.Caller, result.Reason );
			return;
		}

		if ( result.Done )
		{
			Notices.SendLocalizedNotice( Rpc.Caller, "upload", BlueprintLook.Accent, "#blueprint.loaded",
				new() { { "count", result.Count.ToString() } }, 3 );
		}
	}

	// One line per failed upload, not one per chunk.
	void RefuseUpload( Connection caller, string reason )
	{
		uploadRefused = true;
		BlueprintRefuse.Send( caller, reason );
	}

	void OnPaste()
	{
		if ( copy is null ) return;

		var select = TraceSelect();
		if ( !CanPlace( select ) ) return;

		RequestPaste( select, EyeYaw(), PasteFrozen, PasteAtOriginal, KeepConstraints );
	}

	/// <summary>
	/// Starts a queued paste of this player's blueprint on the host.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	void RequestPaste( SelectionPoint point, float yaw, bool frozen, bool original, bool constraints )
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

	// Every root of one paste goes into one undo entry.
	void AddPasteUndo( List<GameObject> roots )
	{
		undoGroup++;
		foreach ( var go in roots )
			AddUndoObject( go, "#blueprint.undo.paste", undoGroup );
	}

	void OnClear()
	{
		if ( copy is null ) return;

		SetCopy( null );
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
