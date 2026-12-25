/// <summary>
/// Test-only helper: builds props, links and welds in their own lane of the world near the local
/// player, runs Blueprint's host hooks as the local connection, and removes everything afterwards.
/// Each test uses a different lane so area selections never see another test's objects.
/// Lanes are 600 units apart, so keep |lane| at 13 or under: lanes past that start beyond the default
/// MaxPasteDistance and pastes there are refused as too far.
/// </summary>
public sealed class BlueprintTestWorld
{
	readonly List<GameObject> made = new();
	readonly List<BlueprintPasteJob> accepted = new();

	/// <summary>
	/// The centre of this test's lane.
	/// </summary>
	public Vector3 Base { get; set; }

	/// <summary>
	/// The connection every request comes from: the host's own.
	/// </summary>
	public Connection Caller => Connection.Local;

	/// <summary>
	/// The local player.
	/// </summary>
	public Player Player => Player.FindLocalPlayer();

	/// <summary>
	/// A clean lane: a fresh paste runner, no Blueprint state for the caller, and the default policy
	/// without the paste, copy and upload cooldowns, the server-wide copy rates or the read allowances
	/// (the tests copy and paste many times within one frame), and without the paste and removal time lanes
	/// (tests of the budgets set them themselves). A paste request never reads: run it with RunPaste.
	/// </summary>
	public BlueprintTestWorld( int lane )
	{
		var player = Player.FindLocalPlayer();
		var origin = player.IsValid() ? player.WorldPosition : Vector3.Zero;
		Base = origin + new Vector3( 300f, lane * 600f, 1200f );

		BlueprintPasteDriver.StopAll( Game.ActiveScene );
		BlueprintCallers.Forget( Connection.Local );
		BlueprintPolicy.Current().Reset();
		BlueprintPolicy.Current().PasteCooldown = 0f;
		BlueprintPolicy.Current().CopyCooldown = 0f;
		BlueprintPolicy.Current().UploadCooldown = 0f;
		BlueprintPolicy.Current().CopiesPerSecondTotal = 0;
		Unlimited();
	}

	/// <summary>
	/// Switches off the read budget, the read allowances, the copy object rate and the Paste and Removal
	/// time lanes (the object caps stay), so a synchronous test
	/// reads each paste in one RunPaste or StepPastes and copies as often as it likes.
	/// </summary>
	public static void Unlimited()
	{
		var policy = BlueprintPolicy.Current();
		policy.PrepareObjectsPerTick = 0;
		policy.ReadObjectsPerMinute = 0;
		policy.ServerReadObjectsPerSecond = 0;
		policy.CopyObjectsPerSecondTotal = 0;
		policy.PasteMsPerTick = 0;
		policy.RemovalMsPerTick = 0;
	}

	/// <summary>
	/// A spawned-looking prop (cube model, box collider, moving body, owned by the caller) at
	/// <paramref name="offset"/> from <see cref="Base"/>.
	/// </summary>
	public GameObject Prop( Vector3 offset, string name = "blueprint_test_prop" )
	{
		var go = Loose( offset, name );
		Ownable.Set( go, Caller );
		return go;
	}

	/// <summary>
	/// Like <see cref="Prop"/> but with no owner record, as map props have.
	/// </summary>
	public GameObject Loose( Vector3 offset, string name = "blueprint_test_loose" )
	{
		var go = new GameObject( true, name );
		go.WorldPosition = Base + offset;
		go.AddComponent<ModelRenderer>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = new Vector3( 50f, 50f, 50f );
		go.AddComponent<Rigidbody>();
		made.Add( go );
		return go;
	}

	/// <summary>
	/// A ManualLink pair between two roots, the way Sandbox wires them. Returns both link objects.
	/// </summary>
	public GameObject[] Link( GameObject first, GameObject second )
	{
		var firstLink = new GameObject( first, false, "link" );
		var secondLink = new GameObject( second, false, "link" );
		firstLink.AddComponent<ManualLink>().Body = secondLink;
		secondLink.AddComponent<ManualLink>().Body = firstLink;
		firstLink.Enabled = true;
		secondLink.Enabled = true;
		return new[] { firstLink, secondLink };
	}

	/// <summary>
	/// A weld between two roots, the way Sandbox's weld tool builds one: a joint object under the first,
	/// an anchor under the second, both tagged "constraint". Returns the joint.
	/// </summary>
	public FixedJoint Weld( GameObject first, GameObject second )
	{
		var anchor = new GameObject( second, false, "weld" );
		anchor.Tags.Add( "constraint" );

		var holder = new GameObject( first, false, "weld" );
		holder.Tags.Add( "constraint" );
		var joint = holder.AddComponent<FixedJoint>();
		joint.Body = anchor;

		anchor.Enabled = true;
		holder.Enabled = true;
		return joint;
	}

	/// <summary>
	/// Roots of the last copy or upload.
	/// </summary>
	public int LastCount { get; set; }

	/// <summary>
	/// The refusal that ended the last copy in the Copy lane, or null. A refusal found when the copy is
	/// made reaches the player as a notice, so tests read it here.
	/// </summary>
	public string LastCopyRefusal { get; set; }

	/// <summary>
	/// The blueprint JSON of the last copy.
	/// </summary>
	public string LastText { get; set; }

	/// <summary>
	/// Roots the last paste will create.
	/// </summary>
	public int LastTotal { get; set; }

	/// <summary>
	/// Whether the last upload finished.
	/// </summary>
	public bool LastDone { get; set; }

	/// <summary>
	/// Copies <paramref name="target"/> and what's connected through the host hook, aimed at its position.
	/// Returns the refusal reason or null; the result goes in <see cref="LastCount"/> and <see cref="LastText"/>.
	/// A copy is made in the runner's Copy lane (the answer only says it started): this runs the lane to
	/// the end, so the tests see the finished copy as they always did.
	/// </summary>
	public string Copy( GameObject target, float yaw = 0f )
	{
		var result = BlueprintHost.Hooks().Copy( new BlueprintSelection
		{
			Caller = Caller,
			Target = target,
			Point = target.IsValid() ? target.WorldPosition : Base,
			Yaw = yaw
		} );

		FinishCopy( result );
		LastCount = BlueprintCallers.For( Caller )?.Clip?.Data?.Count ?? 0;
		LastText = BlueprintCallers.For( Caller )?.Clip?.Data?.Text;
		return result.Reason;
	}

	/// <summary>
	/// Copies an area around <paramref name="offset"/> through the host hook; the refusal reason or null.
	/// Like <see cref="Copy"/>, this runs the copy lane to the end.
	/// </summary>
	public string CopyArea( Vector3 offset, float size, bool connected )
	{
		var result = BlueprintHost.Hooks().Copy( new BlueprintSelection
		{
			Caller = Caller,
			Player = Player,
			Point = Base + offset,
			Area = true,
			AreaSize = size,
			AreaConnected = connected
		} );

		FinishCopy( result );
		LastCount = BlueprintCallers.For( Caller )?.Clip?.Data?.Count ?? 0;
		LastText = BlueprintCallers.For( Caller )?.Clip?.Data?.Text;
		return result.Reason;
	}

	// Runs a copy the lane accepted to the end (each StepCopies is one step). A refusal found later, or
	// nothing held afterwards, leaves the counts as they were.
	void FinishCopy( BlueprintResult result )
	{
		LastCopyRefusal = null;
		if ( result.Refused ) return;

		var session = BlueprintCallers.For( Caller );
		var job = session?.CopyJob;
		if ( job is null ) return;

		var driver = BlueprintPasteDriver.For( Game.ActiveScene );
		var guard = 0;
		while ( !job.IsDone && driver is not null && guard++ < 2000 ) driver.StepCopies( false );

		LastCopyRefusal = job.Refusal;
	}

	/// <summary>
	/// Starts a paste through the host hook at <paramref name="offset"/> from <see cref="Base"/> (null for
	/// no aim point), remembering what it creates. Returns the refusal reason or null.
	/// </summary>
	public string Paste( Vector3? offset, float yaw = 0f, bool frozen = true, bool original = false, bool constraints = true )
	{
		var result = BlueprintHost.Hooks().Paste( new BlueprintPasteRequest
		{
			Caller = Caller,
			Player = Player,
			Point = offset is { } at ? Base + at : null,
			Yaw = yaw,
			Frozen = frozen,
			AtOriginal = original,
			KeepConstraints = constraints
		} );

		LastTotal = result.Total;
		// Admission only enqueues. The runner populates Roots later, and the next request
		// may replace the caller's Job before this fixture cleans up.
		if ( !result.Refused && BlueprintCallers.For( Caller )?.Job is { } job ) accepted.Add( job );
		return result.Reason;
	}

	/// <summary>
	/// Pastes and runs the paste to the end at once. Returns the refusal of the request, or else of the
	/// read (a paste is read on later steps, so the checks on what it read refuse it then), or null.
	/// </summary>
	public string PasteRun( Vector3? offset, float yaw = 0f, bool frozen = true, bool original = false, bool constraints = true )
	{
		var refused = Paste( offset, yaw, frozen, original, constraints );
		if ( refused is not null ) return refused;

		RunPaste();
		return BlueprintCallers.For( Caller )?.Job?.Refusal;
	}

	/// <summary>
	/// Pastes and runs the paste to the end at once. Returns the pasted roots, empty when refused.
	/// </summary>
	public List<GameObject> PasteNow( Vector3? offset, float yaw = 0f, bool frozen = true, bool original = false, bool constraints = true )
	{
		if ( Paste( offset, yaw, frozen, original, constraints ) is not null ) return new List<GameObject>();

		RunPaste();
		return PastedRoots().Where( x => x.IsValid() ).ToList();
	}

	/// <summary>
	/// Every root of the caller's current or last paste.
	/// </summary>
	public List<GameObject> PastedRoots() => BlueprintCallers.For( Caller )?.Job?.Roots.ToList() ?? new List<GameObject>();

	/// <summary>
	/// Runs the caller's current paste to the end.
	/// </summary>
	public void RunPaste()
	{
		var job = BlueprintCallers.For( Caller )?.Job;
		if ( job is null ) return;

		job.RunToEnd();
		made.AddRange( job.Roots );
	}

	/// <summary>
	/// Uploads <paramref name="text"/> in chunks of <paramref name="size"/> through the host hooks.
	/// Returns the first refusal or null; <see cref="LastDone"/> and <see cref="LastCount"/> come from
	/// the last chunk.
	/// </summary>
	public string Upload( string text, int size )
	{
		LastDone = false;
		LastCount = 0;

		var hooks = BlueprintHost.Hooks();
		var chunks = BlueprintChunks.Split( text, size );
		var begin = hooks.UploadBegin( Caller, text.Length, chunks.Count );
		if ( begin.Refused ) return begin.Reason;

		for ( var i = 0; i < chunks.Count; i++ )
		{
			var result = hooks.UploadChunk( Caller, i, chunks[i] );
			if ( result.Refused ) return result.Reason;

			LastDone = result.Done;
			LastCount = result.Count;
		}

		return null;
	}

	/// <summary>
	/// Remembers <paramref name="objects"/> for cleanup.
	/// </summary>
	public void Track( IEnumerable<GameObject> objects ) => made.AddRange( objects );

	/// <summary>
	/// Removes everything this test made and resets Blueprint's state.
	/// </summary>
	public void Clean()
	{
		BlueprintPasteDriver.StopAll( Game.ActiveScene );
		BlueprintCallers.Forget( Caller );
		BlueprintPolicy.Current().Reset();

		// StopAll handles unfinished jobs. Completed jobs already left the runner.
		foreach ( var job in accepted )
		{
			if ( job.IsDone && !job.IsCancelled ) made.AddRange( job.Roots );
		}
		accepted.Clear();

		foreach ( var go in made )
		{
			if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
		}

		made.Clear();
	}
}
