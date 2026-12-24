using Sandbox.UI;

/// <summary>
/// Places Chips and gives them programs. The program being edited lives on the tool (the
/// settings sheet is its editor); primary fire uploads it to the aimed-at chip, or places a new
/// chip running it. Secondary fire copies an owned chip's program into the editor; reload
/// restarts a chip. Uploads travel in chunks and are checked, compiled and limited on the host.
/// </summary>
[Title( "#circuit.chip.tool.name" )]
[Icon( "memory" )]
[ClassName( "circuit_chip" )]
[HiddenToolMode]
public class CircuitChipTool : ToolMode, ICustomSettingsSheet
{
	protected override IEnumerable<ToolHint> ExtraHints => CircuitHelpKey.Hints();

	readonly List<string> upload = new();
	int uploadCount;
	readonly List<double> chunkTimes = new();
	readonly List<string> download = new();
	readonly List<string> outbox = new();
	readonly List<double> sentTimes = new();
	int afterOutbox;
	int outboxRequest;
	int outboxReview;
	int receivedReview;
	double reviewDeadline;
	int pendingReview;

	public string LayoutWarning { get; private set; }
	public bool ReviewingLayout => receivedReview != 0 && LayoutWarning is not null && HasProgramAnswer &&
		Refusal == "circuit.refuse.chip_layout" && Time.NowDouble < reviewDeadline;

	public void CancelLayoutReview()
	{
		if ( receivedReview == 0 ) return;
		var review = receivedReview;
		InvalidateProgramAnswer();
		DismissLayout( review );
	}

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void DismissLayout( int review )
	{
		if ( pendingLayout is not null && pendingLayout.Caller == Rpc.Caller && review == pendingReview )
			pendingLayout = null;
	}

	int nextRequest;
	int pendingRequest;
	string editorSource = CircuitChipSamples.Counter;
	int total;
	SelectionPoint afterPoint;
	bool aimedChip;
	string aimedPorts;
	string draftSource;
	List<CircuitChipPort> draftPorts;

	/// <summary>
	/// The program in the editor.
	/// </summary>
	[Property, Hide]
	public string Source
	{
		get => editorSource;
		set
		{
			if ( editorSource != value ) InvalidateProgramAnswer();
			editorSource = value;
		}
	}

	/// <summary>Only a reply to the current editor submission may annotate this document.</summary>
	public bool HasProgramAnswer { get; private set; }

	public void InvalidateProgramAnswer()
	{
		pendingRequest = 0;
		receivedReview = 0;
		LayoutWarning = null;
		outboxReview = 0;
		HasProgramAnswer = false;
	}

	/// <summary>Zero is reserved for actions unrelated to an editor submission.</summary>
	public int BeginProgramRequest()
	{
		receivedReview = 0;
		LayoutWarning = null;
		nextRequest = nextRequest == int.MaxValue ? 1 : nextRequest + 1;
		pendingRequest = nextRequest;
		HasProgramAnswer = false;
		return pendingRequest;
	}

	/// <summary>
	/// The Circuit tab's Chip editor saves and loads this library path. Empty means no file.
	/// </summary>
	/// <remarks>
	/// Not hidden: the Tools tab only builds a tool's sheet, and so the editor, when the tool has a visible property.
	/// </remarks>
	[Property, Title( "#circuit.chip.editor.name" )]
	public string FileName { get; set; } = "";

	/// <summary>
	/// Included files copied from a chip with secondary fire, used when the library has no file
	/// at that path.
	/// </summary>
	public Dictionary<string, string> CopiedIncludes { get; set; } = new();

	/// <summary>
	/// The host's errors for the last upload or check, packed (see <see cref="CircuitChipDiagnostic.Pack"/>).
	/// </summary>
	public string Diagnostics { get; set; } = "";

	/// <summary>
	/// The refusal phrase key of the host's last answer, or null when it went through.
	/// </summary>
	public string Refusal { get; set; }

	/// <summary>
	/// How many answers the host has sent; the editor refreshes when it changes.
	/// </summary>
	public int Answers { get; set; }

	/// <summary>
	/// The host's ChunkChars, synced so a client cuts its uploads the way the host checks them
	/// (0 until the host has shared it: the local policy is used).
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public int HostChunkChars { get; set; }

	/// <summary>
	/// The host's ChunksPerSecond (-1: no limit; 0 until shared), so a client paces its uploads under it.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public int HostChunksPerSecond { get; set; }

	/// <summary>
	/// The host's MaxChunks (0 until shared), the most chunks a copied program may come back in.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public int HostMaxChunks { get; set; }

	/// <summary>
	/// The program as it was last loaded, saved or copied, so the editor and the copy action can
	/// ask before throwing away unsaved changes.
	/// </summary>
	public string SavedSource { get; set; } = CircuitChipSamples.Counter;

	/// <summary>
	/// Asks for a second press before unsaved changes are thrown away (editor and copy).
	/// </summary>
	public CircuitChipDiscardGuard Discard { get; set; } = new();

	/// <summary>
	/// Upload chunks waiting to be sent under the host's chunk rate, then the action that uses them.
	/// </summary>
	public int Queued => outbox.Count;

	/// <summary>
	/// The description of the equipped tool.
	/// </summary>
	public override string Description => "#circuit.chip.tool.description";

	/// <summary>
	/// The editor.
	/// </summary>
	public int District { get; set; }
	public string PlacementLabel { get; set; } = "";
	int uploadDistrict;
	string uploadLabel = "";

	public void BuildSettingsSheet( Panel body )
	{
		CircuitHelpPanel.AddButton( body, "chip" );
		body.AddChild( new CircuitChipEditor( this ) );
	}

	string ReadPrimaryHint() => PrimaryHint;
	string ReadSecondaryHint() => CopyHint;
	string ReadReloadHint() => ResetHint;

	// Overrides, not RegisterAction: the engine keeps no delegate of ours, so a script reload breaks nothing.
	// Set where the actions would be registered, so nothing fires or shows before the tool has started.
	bool actions;

	public override string PrimaryAction => actions ? ReadPrimaryHint() : null;
	public override string SecondaryAction => actions ? ReadSecondaryHint() : null;
	public override string ReloadAction => actions ? ReadReloadHint() : null;

	void RunActions()
	{
		if ( !actions ) return;
		if ( Input.Pressed( "attack1" ) ) OnUpload();
		if ( Input.Pressed( "attack2" ) ) OnCopy();
		if ( Input.Pressed( "reload" ) ) OnReset();
	}

	protected override void OnStart()
	{
		base.OnStart();

		actions = !IsProxy;
		// The first Circuit part of a game may be this tool's chip, and it compiles before it is placed.
		// Last: code after a load still runs in the old script generation.
		CircuitExtenderLoader.Load();
	}

	/// <summary>
	/// A hint for an action that needs a chip under the crosshair: <paramref name="phrase"/> when
	/// aiming at one, else none.
	/// </summary>
	public static string ChipHint( bool aimedChip, string phrase ) => aimedChip ? phrase : null;

	/// <summary>
	/// Whether the last <see cref="Aim"/> found a chip under the crosshair.
	/// </summary>
	public bool AimedChip => aimedChip;

	/// <summary>
	/// The primary hint: reprogram over a chip, else place one.
	/// </summary>
	public string PrimaryHint => aimedChip ? "#circuit.chip.hint.upload" : "#circuit.chip.hint.place";

	/// <summary>
	/// The secondary hint: copy, only over a chip.
	/// </summary>
	public string CopyHint => ChipHint( aimedChip, "#circuit.chip.hint.copy" );

	/// <summary>
	/// The reload hint: restart, only over a chip.
	/// </summary>
	public string ResetHint => ChipHint( aimedChip, "#circuit.chip.hint.reset" );

	/// <summary>
	/// Over a chip, its ports; else the ports the editor's program would give a new one.
	/// </summary>
	public override ToolStatus? Status
	{
		get
		{
			var ports = aimedPorts is null ? DraftPorts() : CircuitChipPortSpec.Parse( aimedPorts );
			return new ToolStatus( $"In: {CircuitChipPortScan.Summary( ports, true )}", $"Out: {CircuitChipPortScan.Summary( ports, false )}" );
		}
	}

	// The HUD asks every frame: lex the draft only when it changed.
	List<CircuitChipPort> DraftPorts()
	{
		if ( draftPorts is null || draftSource != editorSource )
		{
			draftSource = editorSource;
			draftPorts = CircuitChipPortScan.Ports( draftSource );
		}

		return draftPorts;
	}

	/// <summary>
	/// Valid over any surface the player may build on. Draws the placement ghost where a new chip
	/// would go (not over a chip, which primary fire reprograms instead).
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		Aim( select );

		base.OnControl();
		RunActions();

		if ( !select.IsValid() || aimedChip ) return;

		var surface = CircuitPlacement.Face( select, Player.EyeTransform.Rotation ).WorldTransform();
		if ( !TryPreviewPlacement( surface, out var ghostModel, out var placed, District ) ) return;

		DebugOverlay.Model( ghostModel, color: CircuitLook.Ghost( IsValidState ), transform: placed, castShadows: false );
	}

	/// <summary>The new chip's preview uses the same catalogue model and placement as the host.</summary>
	public static bool TryPreviewPlacement( Transform surface, out Model model, out Transform placed, int district = 0 )
	{
		placed = default;
		model = null;
		if ( !CircuitPlacement.IsFinite( surface.Position ) || !CircuitPlacement.IsFinite( surface.Rotation ) ) return false;

		var look = CircuitLooks.Find( "chip", district );
		var candidate = look?.Model();
		if ( !CanPreviewModel( candidate ) ) return false;

		model = candidate;
		placed = CircuitLooks.Place( surface, look );
		return true;
	}

	/// <summary>Never draw the engine's error placeholder as a chip.</summary>
	public static bool CanPreviewModel( Model model ) => model is not null && !model.IsError && CircuitDistrict.Matches( model, CircuitField.PathFor( "chip" ) );

	/// <summary>
	/// Takes in what the crosshair is on: sets <see cref="ToolMode.IsValidState"/> (a surface the local
	/// player may build on) and whether it is a chip, which the hints read.
	/// </summary>
	public void Aim( SelectionPoint select )
	{
		var chip = select.IsValid() ? select.GameObject.GetComponentInParent<CircuitChipComponent>() : null;
		aimedChip = chip is not null;
		aimedPorts = chip is null ? null : chip.PortSpec ?? "";
		IsValidState = select.IsValid() && OwnableExtensions.HasAccess( select.GameObject, Connection.Local )
			&& (aimedChip || CircuitLooks.Find( "chip", District ) is not null);
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( Networking.IsHost ) ShareHostState();
		if ( !IsProxy ) Pump( Time.NowDouble );
	}

	/// <summary>
	/// Host only: mirrors the host's chunk limits onto the synced properties. Runs every frame on the host.
	/// </summary>
	public void ShareHostState()
	{
		var policy = CircuitChipPolicy.Current();
		var chars = Math.Max( 1, policy.ChunkChars );
		var rate = policy.ChunksPerSecond > 0 ? policy.ChunksPerSecond : -1;
		if ( HostChunkChars != chars ) HostChunkChars = chars;
		if ( HostChunksPerSecond != rate ) HostChunksPerSecond = rate;
		if ( HostMaxChunks != policy.MaxChunks ) HostMaxChunks = policy.MaxChunks;
	}

	/// <summary>
	/// The chunk size uploads are cut to: the host's, once shared, else this machine's policy.
	/// </summary>
	public int ChunkChars => Math.Max( 1, HostChunkChars > 0 ? HostChunkChars : CircuitChipPolicy.Current().ChunkChars );

	/// <summary>
	/// How many chunks this machine sends per second: a little under the host's ChunksPerSecond, so
	/// chunks bunched up by the network still arrive under it (no limit when the host has none).
	/// </summary>
	public int SendRate
	{
		get
		{
			var rate = HostChunksPerSecond != 0 ? HostChunksPerSecond : CircuitChipPolicy.Current().ChunksPerSecond;
			return rate <= 0 ? 0 : Math.Max( 1, rate - 2 );
		}
	}

	/// <summary>
	/// <paramref name="packed"/> cut into chunks of <see cref="ChunkChars"/>.
	/// </summary>
	public List<string> Cut( string packed )
	{
		packed ??= "";
		var size = ChunkChars;
		var count = Math.Max( 1, (packed.Length + size - 1) / size );
		var chunks = new List<string>( count );
		for ( var i = 0; i < count; i++ )
		{
			var start = i * size;
			chunks.Add( packed.Substring( Math.Min( start, packed.Length ), Math.Max( 0, Math.Min( size, packed.Length - start ) ) ) );
		}

		return chunks;
	}

	/// <summary>
	/// The editor's program with its includes, packed for upload. Includes come from the
	/// player's library, then from <see cref="CopiedIncludes"/>.
	/// </summary>
	public string PackedBundle()
	{
		var files = new CircuitChipFiles();
		var copied = CopiedIncludes ?? new Dictionary<string, string>();
		var bundle = CircuitChipBundle.Gather( Source ?? "", ( string path ) => files.Load( path ) ?? (copied.TryGetValue( path, out var text ) ? text : null), CircuitChipPolicy.Current().MaxIncludes );
		return bundle.Pack();
	}

	/// <summary>
	/// Queues the editor's program for the host in chunks, then the action that uses it
	/// (<paramref name="action"/>: 0 none, 1 check, 2 upload at the aimed point), and sends what the
	/// host's chunk rate allows now; the rest follows over the next frames. A newer program replaces
	/// one still queued.
	/// </summary>
	public void SendProgram( int action )
	{
		outbox.Clear();
		outbox.AddRange( Cut( PackedBundle() ) );
		outboxReview = action == 2 && ReviewingLayout ? receivedReview : 0;
		outboxRequest = action == 1 || action == 2 ? BeginProgramRequest() : 0;
		total = outbox.Count;
		afterOutbox = action;
		Pump( Time.NowDouble );
	}

	/// <summary>
	/// Sends queued chunks while the send rate allows at <paramref name="now"/>, then the queued
	/// action once every chunk is out. Returns how many chunks it sent.
	/// </summary>
	public int Pump( double now )
	{
		if ( outbox.Count == 0 && afterOutbox == 0 ) return 0;

		var rate = SendRate;
		sentTimes.RemoveAll( t => now - t >= 1 || t > now );
		var sent = 0;
		while ( outbox.Count > 0 && (rate <= 0 || sentTimes.Count < rate) )
		{
			var index = total - outbox.Count;
			var text = outbox[0];
			outbox.RemoveAt( 0 );
			sentTimes.Add( now );
			sent++;
			Part( index, total, text );
		}

		if ( outbox.Count > 0 ) return sent;

		var action = afterOutbox;
		afterOutbox = 0;
		if ( action == 1 ) Check( outboxRequest );
		else if ( action == 2 ) Upload( afterPoint, outboxRequest, outboxReview, uploadDistrict, uploadLabel );
		return sent;
	}

	/// <summary>
	/// Asks the host to compile the editor's program and report its errors.
	/// </summary>
	public void CheckProgram() => SendProgram( 1 );

	void OnUpload()
	{
		var select = TraceSelect();
		if ( !select.IsValid() ) return;

		var fresh = select.GameObject.GetComponentInParent<CircuitChipComponent>() is null;
		if ( fresh && CircuitLooks.Find( "chip", District ) is null )
		{
			Notices.AddNotice( "block", CircuitLook.Invalid, CircuitSheetPhrase.Resolve( "#circuit.refuse.model_missing" ), 3 );
			return;
		}

		afterPoint = fresh ? CircuitPlacement.Face( select, Player.EyeTransform.Rotation ) : select;
		uploadDistrict = District;
		uploadLabel = fresh ? CircuitComponent.CleanLabel( PlacementLabel ) : "";
		SendProgram( 2 );
		ShootEffects( select );
	}

	void OnCopy()
	{
		var select = TraceSelect();
		if ( !select.IsValid() || select.GameObject.GetComponentInParent<CircuitChipComponent>() is null ) return;

		// Copying replaces the editor's program: unsaved changes need a second press.
		if ( !Discard.Allow( "copy", Source, SavedSource, Time.NowDouble, false ) )
		{
			CircuitNotice.Show( "circuit.chip.editor.unsaved" );
			return;
		}

		Copy( select );
		ShootEffects( select );
	}
	void OnReset()
	{
		var select = TraceSelect();
		if ( !select.IsValid() || select.GameObject.GetComponentInParent<CircuitChipComponent>() is null ) return;

		Reset( select );
		ShootEffects( select );
	}

	/// <summary>
	/// One chunk of a program upload. Chunk 0 starts a new upload; chunks must arrive in order,
	/// within the policy's chunk size and count.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Part( int index, int count, string text )
	{
		var policy = CircuitChipPolicy.Current();
		if ( !TakeChunk( policy.ChunksPerSecond ) )
		{
			upload.Clear();
			uploadCount = -1;
			return;
		}

		if ( index == 0 )
		{
			upload.Clear();
			uploadCount = count;
		}

		var fits = count >= 1 && count <= policy.MaxChunks && count == uploadCount && index == upload.Count
			&& text is not null && text.Length <= policy.ChunkChars;
		if ( !fits )
		{
			upload.Clear();
			uploadCount = -1;
			return;
		}

		upload.Add( text );
	}

	/// <summary>
	/// Records one upload chunk if it fits under <paramref name="perSecond"/> in the last second
	/// (0 or less: no limit). A chunk over the rate spoils the upload it belongs to.
	/// </summary>
	bool TakeChunk( int perSecond )
	{
		if ( perSecond <= 0 ) return true;

		var now = Time.NowDouble;
		chunkTimes.RemoveAll( t => now - t >= 1 || t > now );
		if ( chunkTimes.Count >= perSecond ) return false;

		chunkTimes.Add( now );
		return true;
	}

	/// <summary>
	/// The finished upload, or null when none is complete. Forgets it either way.
	/// </summary>
	string TakeUpload()
	{
		var complete = uploadCount > 0 && upload.Count == uploadCount;
		var packed = complete ? string.Concat( upload ) : null;
		upload.Clear();
		uploadCount = -1;
		return packed;
	}

	/// <summary>
	/// Uploads the sent program to the chip at <paramref name="point"/>, or places a new chip
	/// running it there.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Upload( SelectionPoint point, int requestId = 0, int reviewId = 0, int district = 0, string label = "" )
	{
		var review = pendingLayout;
		pendingLayout = null;
		var packed = TakeUpload();
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !point.IsValid() )
		{
			Refuse( caller, "circuit.refuse.no_surface", "", requestId );
			return;
		}

		if ( !CanTarget( point ) )
		{
			Refuse( caller, "circuit.refuse.not_yours", "", requestId );
			return;
		}

		if ( packed is null || (label?.Length ?? 0) > 256 )
		{
			Refuse( caller, "circuit.chip.refuse.bad_upload", "", requestId );
			return;
		}

		var hook = CircuitChipHost.Hooks().Upload;
		var target = point.GameObject.GetComponentInParent<CircuitChipComponent>();
		var request = new CircuitChipRequest { Caller = caller, Bundle = packed, Target = target, District = district, Surface = point.WorldTransform(), WeldTo = point.GameObject };
		if ( review is not null && target.IsValid() && review.Target == target && review.Bundle == packed &&
			review.Caller == caller && reviewId == pendingReview && (requestId == 0 || reviewId != 0) && Time.NowDouble < pendingUntil )
		{
			request.LayoutReview = review.LayoutReview;
			request.NativeReview = review.NativeReview;
		}
		var result = CircuitChipHost.Hooks().Host is null ? CircuitChipResult.Refuse( "circuit.refuse.unavailable" ) : hook( request );
		if ( !result.Ok )
		{
			if ( result.Reason == "circuit.refuse.chip_layout" && target.IsValid() )
			{
				pendingLayout = request;
				pendingReview = requestId;
				pendingUntil = Time.NowDouble + 10;
			}
			Refuse( caller, result.Reason, result.Diagnostics, requestId );
			return;
		}

		var go = result.Object;
		if ( go.IsValid() )
		{
			if ( target is null && go.Components.Get<CircuitChipComponent>( FindMode.EverythingInSelf ) is { } chip )
				chip.WireLabel = label; // The host setter sanitizes before replication.
			SetOwner( go );
			go.NetworkSpawn( true, null );
			Track( go );
			AddUndoObject( go, "#circuit.chip.title" );
		}
		else
		{
			Track( target.GameObject );
		}

		Answer( null, result.Diagnostics, requestId );
		FirePostToolAction( ToolInput.Primary );
	}

	/// <summary>
	/// Compiles the sent program and answers with its errors. Changes nothing in the world.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Check( int requestId = 0 )
	{
		pendingLayout = null;
		var packed = TakeUpload();
		var caller = Rpc.Caller;
		var hook = CircuitChipHost.Hooks().Check;
		var result = packed is null ? CircuitChipResult.Refuse( "circuit.chip.refuse.bad_upload" )
			: CircuitChipHost.Hooks().Host is null ? CircuitChipResult.Refuse( "circuit.refuse.unavailable" )
			: hook( new CircuitChipRequest { Caller = caller, Bundle = packed } );

		Answer( result.Reason, result.Diagnostics, requestId );
	}

	/// <summary>
	/// Sends the program of the owned chip at <paramref name="point"/> back to the caller's editor.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Copy( SelectionPoint point )
	{
		pendingLayout = null;
		if ( !FireToolAction( ToolInput.Secondary ) ) return;

		var caller = Rpc.Caller;
		var chip = point.IsValid() ? point.GameObject.GetComponentInParent<CircuitChipComponent>() : null;
		if ( chip is null )
		{
			Refuse( caller, "circuit.refuse.no_target", "" );
			return;
		}

		if ( !CanTarget( point ) )
		{
			Refuse( caller, "circuit.refuse.not_yours", "" );
			return;
		}

		// Each copy sends the program back in chunks, so it counts against the chunk rate.
		if ( !TakeChunk( CircuitChipPolicy.Current().ChunksPerSecond ) )
		{
			Refuse( caller, "circuit.refuse.too_fast", "" );
			return;
		}

		var bundle = new CircuitChipBundle { Source = chip.Source ?? "", Includes = chip.IncludeMap() };
		var packed = bundle.Pack();
		var size = Math.Max( 1, CircuitChipPolicy.Current().ChunkChars );
		var count = Math.Max( 1, (packed.Length + size - 1) / size );
		for ( var i = 0; i < count; i++ )
		{
			var start = i * size;
			Receive( i, count, packed.Substring( start, Math.Min( size, packed.Length - start ) ) );
		}

		FirePostToolAction( ToolInput.Secondary );
	}

	/// <summary>
	/// Restarts the owned chip at <paramref name="point"/> from scratch (clearing a halt).
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Reset( SelectionPoint point )
	{
		pendingLayout = null;
		if ( !FireToolAction( ToolInput.Reload ) ) return;

		var caller = Rpc.Caller;
		var chip = point.IsValid() ? point.GameObject.GetComponentInParent<CircuitChipComponent>() : null;
		if ( chip is null )
		{
			Refuse( caller, "circuit.refuse.no_target", "" );
			return;
		}

		if ( !CanTarget( point ) )
		{
			Refuse( caller, "circuit.refuse.not_yours", "" );
			return;
		}

		var hook = CircuitChipHost.Hooks().Reset;
		var result = CircuitChipHost.Hooks().Host is null ? CircuitChipResult.Refuse( "circuit.refuse.unavailable" ) : hook( new CircuitChipRequest { Caller = caller, Target = chip } );
		if ( !result.Ok )
		{
			Refuse( caller, result.Reason, result.Diagnostics );
			return;
		}

		Track( chip.GameObject );
		Answer( null, result.Diagnostics );
		FirePostToolAction( ToolInput.Reload );
	}

	// Native labels resolve the recipient's phrase without changing the global language.
	public static string LocalLayoutWarning()
	{
		Panel holder = null;
		try
		{
			holder = new Panel();
			var label = holder.AddChild<Label>();
			label.Text = "#circuit.refuse.chip_layout";
			return ResolveLayoutWarning( label.Text, null ) ?? "";
		}
		catch ( Exception ) { return ""; }
		finally { if ( holder != null ) holder.Delete( true ); }
	}

	static bool ValidLayoutWarning( string line )
	{
		if ( string.IsNullOrEmpty( line ) || line.Length > 240 || line.Trim().Length == 0 ||
			line.Contains( "#" ) || line.Contains( "circuit." ) || line.Contains( "<" ) || line.Contains( ">" ) ||
			line.Contains( "{" ) || line.Contains( "}" ) ) return false;
		foreach ( var c in line ) if ( char.IsControl( c ) ) return false;
		return true;
	}

	public static string ResolveLayoutWarning( string local, string fallback ) =>
		ValidLayoutWarning( local ) ? local : ValidLayoutWarning( fallback ) ? fallback : null;

	static bool ShowLayoutWarning( string line )
	{
		try
		{
			if ( line is null || Notices.Current == null || Notices.Current.Panel == null ) return false;
			return Notices.AddNotice( "block", CircuitLook.Invalid, line, 3f ) != null;
		}
		catch ( Exception ) { return false; }
	}

	void Refuse( Connection caller, string reason, string diagnostics, int requestId = 0 )
	{
		// Only the owner with a current editor upload may show the review.
		if ( requestId > 0 && reason == "circuit.refuse.chip_layout" )
		{
			Answer( reason, diagnostics, requestId, LocalLayoutWarning() );
			return;
		}
		CircuitFixedNotice.Send( caller, reason );
		Answer( reason, diagnostics, requestId );
	}

	/// <summary>
	/// The host's answer to an upload, check or reset: the refusal (or null) and the errors. Only
	/// the host may send it, so another player can't fake an answer in this player's editor.
	/// </summary>
	[Rpc.Owner( NetFlags.HostOnly )]
	public void Answer( string reason, string diagnostics, int requestId = 0, string fallback = "" )
	{
		if ( requestId != 0 && requestId != pendingRequest ) return;
		HasProgramAnswer = requestId != 0;
		if ( HasProgramAnswer ) pendingRequest = 0;
		receivedReview = 0;
		LayoutWarning = null;
		if ( requestId > 0 && reason == "circuit.refuse.chip_layout" )
		{
			var until = Time.NowDouble + 10;
			var line = ResolveLayoutWarning( LocalLayoutWarning(), fallback );
			if ( ShowLayoutWarning( line ) )
			{
				LayoutWarning = line;
				receivedReview = requestId;
				reviewDeadline = until;
			}
			else DismissLayout( requestId );
		}
		Refusal = reason;
		Diagnostics = diagnostics ?? "";
		Answers++;
	}

	/// <summary>
	/// One chunk of a chip's program copied with secondary fire. The last chunk puts it in the
	/// editor. Only the host may send it (another player can't swap this player's program), in at
	/// most the host's MaxChunks chunks of at most its ChunkChars characters.
	/// </summary>
	[Rpc.Owner( NetFlags.HostOnly )]
	public void Receive( int index, int count, string text ) => TakeDownload( index, count, text );

	/// <summary>
	/// Takes one copied chunk (see <see cref="Receive"/>). Returns whether the program is now in the editor.
	/// </summary>
	public bool TakeDownload( int index, int count, string text )
	{
		var maxChunks = HostMaxChunks > 0 ? HostMaxChunks : CircuitChipPolicy.Current().MaxChunks;
		if ( index == 0 ) download.Clear();
		if ( index != download.Count || count < 1 || count > maxChunks || text is null || text.Length > ChunkChars )
		{
			download.Clear();
			return false;
		}

		download.Add( text );
		if ( download.Count < count ) return false;

		var bundle = CircuitChipBundle.Unpack( string.Concat( download ) );
		download.Clear();
		if ( bundle is null ) return false;

		InvalidateProgramAnswer();
		Source = bundle.Source;
		SavedSource = bundle.Source;
		CopiedIncludes = bundle.Includes;
		FileName = "";
		Diagnostics = "";
		Answers++;
		return true;
	}

	CircuitChipRequest pendingLayout;
	double pendingUntil;

	protected override void OnDisabled()
	{
		pendingLayout = null;
		receivedReview = 0;
		LayoutWarning = null;
		outboxReview = 0;
		base.OnDisabled();
	}
}
