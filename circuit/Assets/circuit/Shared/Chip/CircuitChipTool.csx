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
[Group( "#circuit.group" )]
public class CircuitChipTool : ToolMode, ICustomSettingsSheet
{
	readonly List<string> upload = new();
	int uploadCount;
	readonly List<double> chunkTimes = new();
	readonly List<string> download = new();
	Model ghostModel;
	bool aimedChip;

	/// <summary>
	/// The program in the editor.
	/// </summary>
	[Property, Hide]
	public string Source { get; set; } = CircuitChipSamples.Counter;

	/// <summary>
	/// The library path the editor saves to and loads from ("" for none).
	/// </summary>
	[Property, Hide]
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
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#circuit.chip.tool.description";

	/// <summary>
	/// The editor.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		body.AddChild( new CircuitChipEditor( this ) );
	}

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => aimedChip ? "#circuit.chip.hint.upload" : "#circuit.chip.hint.place", OnUpload );
		RegisterAction( ToolInput.Secondary, () => "#circuit.chip.hint.copy", OnCopy );
		RegisterAction( ToolInput.Reload, () => "#circuit.chip.hint.reset", OnReset );
	}

	/// <summary>
	/// Valid over any surface the player may build on. Draws the placement ghost where a new chip
	/// would go (not over a chip, which primary fire reprograms instead).
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = select.IsValid() && OwnableExtensions.HasAccess( select.GameObject, Connection.Local );
		aimedChip = select.IsValid() && select.GameObject.GetComponentInParent<CircuitChipComponent>() is not null;

		base.OnControl();

		if ( !select.IsValid() || aimedChip ) return;

		ghostModel ??= CircuitPlacement.BoxModel();
		var surface = select.WorldTransform();
		if ( ghostModel is null || !CircuitPlacement.IsFinite( surface.Position ) ) return;

		DebugOverlay.Model( ghostModel, color: CircuitLook.Ghost( IsValidState ), transform: CircuitPlacement.Place( surface, ghostModel ), castShadows: false );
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
	/// Sends the editor's program to the host in chunks (it then waits for an action that uses it).
	/// </summary>
	public void SendProgram()
	{
		var packed = PackedBundle();
		var size = Math.Max( 1, CircuitChipPolicy.Current().ChunkChars );
		var count = Math.Max( 1, (packed.Length + size - 1) / size );

		for ( var i = 0; i < count; i++ )
		{
			var start = i * size;
			Part( i, count, packed.Substring( start, Math.Min( size, packed.Length - start ) ) );
		}
	}

	/// <summary>
	/// Asks the host to compile the editor's program and report its errors.
	/// </summary>
	public void CheckProgram()
	{
		SendProgram();
		Check();
	}

	void OnUpload()
	{
		var select = TraceSelect();
		if ( !select.IsValid() ) return;

		SendProgram();
		Upload( select );
		ShootEffects( select );
	}

	void OnCopy()
	{
		var select = TraceSelect();
		if ( !select.IsValid() || select.GameObject.GetComponentInParent<CircuitChipComponent>() is null ) return;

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
	public void Upload( SelectionPoint point )
	{
		var packed = TakeUpload();
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( !point.IsValid() )
		{
			Refuse( caller, "circuit.refuse.no_target", "" );
			return;
		}

		if ( !CanTarget( point ) )
		{
			Refuse( caller, "circuit.refuse.not_yours", "" );
			return;
		}

		if ( packed is null )
		{
			Refuse( caller, "circuit.chip.refuse.bad_upload", "" );
			return;
		}

		var hook = CircuitChipHost.Hooks().Upload;
		var target = point.GameObject.GetComponentInParent<CircuitChipComponent>();
		var request = new CircuitChipRequest { Caller = caller, Bundle = packed, Target = target, Surface = point.WorldTransform(), WeldTo = point.GameObject };
		var result = hook is null ? CircuitChipResult.Refuse( "circuit.refuse.unavailable" ) : hook( request );
		if ( !result.Ok )
		{
			Refuse( caller, result.Reason, result.Diagnostics );
			return;
		}

		var go = result.Object;
		if ( go.IsValid() )
		{
			SetOwner( go );
			go.NetworkSpawn( true, null );
			Track( go );
			AddUndoObject( go, "#circuit.chip.title" );
		}
		else
		{
			Track( target.GameObject );
		}

		Answer( null, result.Diagnostics );
		FirePostToolAction( ToolInput.Primary );
	}

	/// <summary>
	/// Compiles the sent program and answers with its errors. Changes nothing in the world.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Check()
	{
		var packed = TakeUpload();
		var caller = Rpc.Caller;
		var hook = CircuitChipHost.Hooks().Check;
		var result = packed is null ? CircuitChipResult.Refuse( "circuit.chip.refuse.bad_upload" )
			: hook is null ? CircuitChipResult.Refuse( "circuit.refuse.unavailable" )
			: hook( new CircuitChipRequest { Caller = caller, Bundle = packed } );

		Answer( result.Reason, result.Diagnostics );
	}

	/// <summary>
	/// Sends the program of the owned chip at <paramref name="point"/> back to the caller's editor.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Copy( SelectionPoint point )
	{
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
		var result = hook is null ? CircuitChipResult.Refuse( "circuit.refuse.unavailable" ) : hook( new CircuitChipRequest { Caller = caller, Target = chip } );
		if ( !result.Ok )
		{
			Refuse( caller, result.Reason, result.Diagnostics );
			return;
		}

		Track( chip.GameObject );
		Answer( null, result.Diagnostics );
		FirePostToolAction( ToolInput.Reload );
	}

	void Refuse( Connection caller, string reason, string diagnostics )
	{
		CircuitRefuse.Send( caller, reason );
		Answer( reason, diagnostics );
	}

	/// <summary>
	/// The host's answer to an upload, check or reset: the refusal (or null) and the errors.
	/// </summary>
	[Rpc.Owner]
	public void Answer( string reason, string diagnostics )
	{
		Refusal = reason;
		Diagnostics = diagnostics ?? "";
		Answers++;
	}

	/// <summary>
	/// One chunk of a chip's program copied with secondary fire. The last chunk puts it in the editor.
	/// </summary>
	[Rpc.Owner]
	public void Receive( int index, int count, string text )
	{
		if ( index == 0 ) download.Clear();
		if ( index != download.Count || count < 1 || count > 64 || text is null )
		{
			download.Clear();
			return;
		}

		download.Add( text );
		if ( download.Count < count ) return;

		var bundle = CircuitChipBundle.Unpack( string.Concat( download ) );
		download.Clear();
		if ( bundle is null ) return;

		Source = bundle.Source;
		CopiedIncludes = bundle.Includes;
		FileName = "";
		Diagnostics = "";
		Answers++;
	}
}
