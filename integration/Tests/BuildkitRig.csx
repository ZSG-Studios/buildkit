/// <summary>
/// Test-only helper for the cross-addon tests: builds owned props in its own lane of the world near the
/// local player, puts Circuit components on them, wires them the Circuit way and the stock Sandbox way,
/// runs Blueprint's host hooks as the local connection, and removes everything it made. Make one per
/// test and call <see cref="Clean"/> in a finally block. Not a test itself (the runner only calls
/// classes whose name ends in Tests).
/// </summary>
public sealed class BuildkitRig
{
	readonly List<GameObject> made = new();
	readonly int circuitSpawns = CircuitPolicy.Current().SpawnsPerSecond;
	readonly int circuitLinks = CircuitPolicy.Current().LinksPerSecond;
	readonly int circuitWires = CircuitPolicy.Current().MaxWiresPerComponent;
	readonly int circuitComponents = CircuitPolicy.Current().MaxComponentsPerPlayer;
	readonly int alignRate = AlignServerHost.Policy().MaxRequestsPerSecond;
	readonly int alignTickTotal = AlignServerHost.Policy().MaxRequestsPerTickTotal;
	readonly double alignTickMs = AlignServerHost.Policy().RequestsMsPerTick;
	readonly float alignMove = AlignServerHost.Policy().MaxMoveDistance;
	readonly int alignMarkers = AlignServerHost.Policy().MaxUndoMarkers;

	/// <summary>
	/// The centre of this test's lane. Lanes are 600 units apart; keep |lane| at 10 or under so pastes
	/// stay inside Blueprint's default reach.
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
	/// A clean lane: no Blueprint, Stack, Circuit or Align state left for the caller, and the cooldowns
	/// and rates one synchronous test would trip switched off.
	/// </summary>
	public BuildkitRig( int lane )
	{
		var player = Player.FindLocalPlayer();
		var origin = player.IsValid() ? player.WorldPosition : Vector3.Zero;
		Base = origin + new Vector3( -400f, lane * 600f, 1600f );

		BlueprintPasteDriver.StopAll( Game.ActiveScene );
		BlueprintCallers.Forget( Connection.Local );
		BlueprintPolicy.Current().Reset();
		BlueprintPolicy.Current().PasteCooldown = 0f;
		BlueprintPolicy.Current().CopyCooldown = 0f;

		CircuitPolicy.Current().SpawnsPerSecond = 0;
		CircuitPolicy.Current().LinksPerSecond = 0;
		CircuitChipPolicy.Current().Reset();
		CircuitLimits.Reset();

		StackServerHost.Clear( Game.ActiveScene );
		StackServerHost.Policy().Reset();

		AlignServerHost.Policy().MaxRequestsPerSecond = 0;
		AlignServerHost.Policy().MaxRequestsPerTickTotal = 0;
		AlignServerHost.Policy().RequestsMsPerTick = 0;
		AlignServerHost.Rate().Clear();
	}

	/// <summary>
	/// A spawned-looking prop (cube model, box collider, frozen body, owned by the caller) at
	/// <paramref name="offset"/> from <see cref="Base"/>.
	/// </summary>
	public GameObject Prop( Vector3 offset, string name = "buildkit_test_prop" )
	{
		var go = new GameObject( false, name );
		go.WorldPosition = Base + offset;
		go.Tags.Add( "removable" );
		var prop = go.AddComponent<Prop>();
		prop.Model = Model.Cube;
		var bounds = Model.Cube.Bounds;
		var collider = go.AddComponent<BoxCollider>();
		collider.Scale = bounds.Size;
		collider.Center = bounds.Center;
		var body = go.AddComponent<Rigidbody>();
		body.MotionEnabled = false;
		Ownable.Set( go, Caller );
		go.Enabled = true;
		made.Add( go );
		return go;
	}

	/// <summary>
	/// A prop carrying the Circuit catalogue component <paramref name="id"/>.
	/// </summary>
	public CircuitComponent Circuit( string id, Vector3 offset, string name, Guid owner = default )
	{
		var go = Prop( offset, name );
		if ( owner != Guid.Empty ) Assign( go, owner );
		var component = CircuitCatalog.Find( id ).Create( go );
		component.CatalogId = id;
		return component;
	}

	/// <summary>
	/// A prop carrying a chip that runs <paramref name="bundle"/>, programmed as the chip tool does.
	/// </summary>
	public CircuitChipComponent Chip( CircuitChipBundle bundle, Vector3 offset, string name, Guid owner = default )
	{
		var go = new GameObject( false, name );
		go.WorldPosition = Base + offset;
		go.AddComponent<ModelRenderer>().Model = Model.Cube;
		go.AddComponent<BoxCollider>().Scale = Model.Cube.Bounds.Size;
		go.AddComponent<Rigidbody>().MotionEnabled = false;
		Ownable.Set( go, Caller );
		made.Add( go );
		if ( owner != Guid.Empty ) Assign( go, owner );

		var chip = go.AddComponent<CircuitChipComponent>();
		chip.Source = bundle.Source;
		chip.CatalogId = "chip";
		CircuitChipSystem.State().Fresh.Add( chip );
		go.Enabled = true;
		CircuitChipSystem.Program( chip, bundle, CircuitChipCompiler.Compile( bundle ) );
		return chip;
	}

	/// <summary>
	/// A Circuit wire from <c>source.output</c> into <c>target.input</c>, made by the host as the wire
	/// tool does. A wire is data: there is no link pair to turn on. Returns the refusal reason, or null.
	/// </summary>
	public string Wire( CircuitComponent source, string output, CircuitComponent target, string input )
	{
		var result = CircuitWiring.Link( new CircuitLinkRequest { Caller = Caller, Source = source, Output = output, Target = target, Input = input } );
		return result.Reason;
	}

	/// <summary>
	/// A stock Sandbox wire, the way Sandbox's link tool makes one: a ManualLink pair between the two
	/// roots, stamped on both ends with the wire it carries, and the connection on the output.
	/// Returns the source side link object.
	/// </summary>
	public static GameObject StockWire( Component source, SignalOutput port, string outputId, Component target, string inputId )
	{
		var sourceLink = new GameObject( source.GameObject.Root, false, "link" );
		var targetLink = new GameObject( target.GameObject.Root, false, "link" );
		var first = sourceLink.AddComponent<ManualLink>();
		var second = targetLink.AddComponent<ManualLink>();
		first.Body = targetLink;
		second.Body = sourceLink;

		foreach ( var link in new[] { first, second } )
		{
			link.SignalSource = source;
			link.SignalOutputId = outputId;
			link.SignalTarget = target;
			link.SignalInputId = inputId;
		}

		port.Connections.Add( new SignalConnection { Target = target, Input = inputId } );
		sourceLink.Enabled = true;
		targetLink.Enabled = true;
		return sourceLink;
	}

	/// <summary>
	/// The last refusal reason from <see cref="Copy"/>, <see cref="Upload"/> or <see cref="Paste"/>.
	/// </summary>
	public string LastReason { get; set; }

	/// <summary>
	/// Roots in the last copy or upload.
	/// </summary>
	public int LastCount { get; set; }

	/// <summary>
	/// Copies <paramref name="target"/> and everything connected to it through Blueprint's host hook.
	/// The copy is made in the runner's Copy lane (the RPC only checks and selects), so this runs the
	/// lane to the end, then reads the held blueprint. Returns the blueprint JSON, or null when
	/// refused (the reason goes in <see cref="LastReason"/>, whatever the lane refused).
	/// </summary>
	public string Copy( GameObject target )
	{
		var result = BlueprintHost.Hooks().Copy( new BlueprintSelection { Caller = Caller, Player = Player, Target = target, Point = target.WorldPosition } );
		LastReason = result.Reason;
		if ( result.Refused ) return null;

		FinishCopy();
		var clip = BlueprintCallers.For( Caller )?.Clip?.Data;
		LastCount = clip?.Count ?? 0;
		LastText = clip?.Text;
		return LastText;
	}

	/// <summary>
	/// Copies an area around <paramref name="offset"/> from <see cref="Base"/> through Blueprint's host
	/// hook, running the copy lane to the end like <see cref="Copy"/>. Returns the blueprint JSON, or
	/// null when refused.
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

		LastReason = result.Reason;
		if ( result.Refused ) return null;

		FinishCopy();
		var clip = BlueprintCallers.For( Caller )?.Clip?.Data;
		LastCount = clip?.Count ?? 0;
		LastText = clip?.Text;
		return LastText;
	}

	/// <summary>
	/// Runs the caller's copy lane to the end, the way the engine does one <c>StepCopies</c> per step.
	/// A copy is asynchronous since Blueprint's sliced copy: the RPC only checks and selects and answers
	/// <c>Copying</c>, and <see cref="BlueprintCopyJob"/> serializes the selection a slice a step. The
	/// one helper every test shares (mirrors <c>BlueprintTestWorld.FinishCopy</c>): after it, the held
	/// blueprint is in <c>BlueprintCallers.For( Caller ).Clip</c>, and a refusal found in the lane (too
	/// big, no room, a group that can't be split) is in <see cref="LastReason"/> and
	/// <c>job.Refusal</c>. While a job is out, a later copy is refused <c>blueprint.refuse.downloading</c>.
	/// </summary>
	public void FinishCopy()
	{
		var session = BlueprintCallers.For( Caller );
		var job = session?.CopyJob;
		if ( job is null ) return;

		var driver = BlueprintPasteDriver.For( Game.ActiveScene );
		var guard = 0;
		while ( job is not null && !job.IsDone && driver is not null && guard++ < 2000 ) driver.StepCopies( false );

		if ( job.Refusal is not null ) LastReason = job.Refusal;
	}

	/// <summary>
	/// Uploads <paramref name="text"/> to the host in chunks of <paramref name="size"/>, as the tool
	/// does after loading a file. Returns the first refusal, or null once the host holds it.
	/// </summary>
	public string Upload( string text, int size )
	{
		var hooks = BlueprintHost.Hooks();
		var chunks = BlueprintChunks.Split( text, size );
		var begin = hooks.UploadBegin( Caller, text.Length, chunks.Count );
		if ( begin.Refused ) return LastReason = begin.Reason;

		var done = false;
		for ( var i = 0; i < chunks.Count; i++ )
		{
			var result = hooks.UploadChunk( Caller, i, chunks[i] );
			if ( result.Refused ) return LastReason = result.Reason;
			done = result.Done;
			LastCount = result.Count;
		}

		return LastReason = done ? null : "the upload didn't finish";
	}

	/// <summary>
	/// Pastes the caller's held blueprint at <paramref name="offset"/> from <see cref="Base"/> through
	/// Blueprint's host hook and runs the paste to the end. Returns the pasted roots, empty when refused.
	/// </summary>
	public List<GameObject> Paste( Vector3 offset, bool frozen = true )
	{
		var result = BlueprintHost.Hooks().Paste( new BlueprintPasteRequest
		{
			Caller = Caller,
			Player = Player,
			Point = Base + offset,
			Frozen = frozen,
			KeepConstraints = true
		} );

		LastReason = result.Reason;
		if ( result.Refused ) return new List<GameObject>();

		var job = BlueprintCallers.For( Caller )?.Job;
		if ( job is null ) return new List<GameObject>();

		FinishPaste( job );
		CircuitSystem.Step( 0 );
		return job.Roots.Where( x => x.IsValid() && !x.IsDestroyed ).ToList();
	}

	/// <summary>Keep partial roots in the cleanup list even if preparation or spawning throws.</summary>
	public void FinishPaste( BlueprintPasteJob job )
	{
		if ( job is null ) return;
		try { job.RunToEnd(); }
		finally { Track( job.Roots ); }
	}

	/// <summary>
	/// The simulated owner number <paramref name="i"/>: 00000000-0000-0000-0000-0000000000NN, so test
	/// logs and counts can name one. <see cref="Simulate"/> puts these in every Owners seam.
	/// </summary>
	public static Guid Owner( int i ) => new Guid( "00000000-0000-0000-0000-" + (i + 1).ToString( "000000000000" ) );

	/// <summary>
	/// Adds <paramref name="n"/> simulated owners to all four addons' Owners seams, so the schedulers
	/// count them as connected players. Returns their ids in order (see <see cref="Owner"/>). Clear
	/// them again through <see cref="Clean"/>.
	/// </summary>
	public static List<Guid> Simulate( int n )
	{
		var owners = new List<Guid>();
		for ( var i = 0; i < n; i++ )
		{
			var id = Owner( i );
			owners.Add( id );
			CircuitOwners.State().Simulated.Add( id );
			BlueprintOwners.State().Simulated.Add( id );
			StackOwners.State().Simulated.Add( id );
			AlignOwners.State().Simulated.Add( id );
		}

		return owners;
	}

	/// <summary>
	/// Keys <paramref name="root"/>'s root to <paramref name="owner"/> in Circuit's seam, so Circuit
	/// counts its components under that owner. Must run before any Circuit component attaches to it.
	/// </summary>
	public static void Assign( GameObject root, Guid owner )
	{
		if ( root.IsValid() ) CircuitOwners.State().Keys[root.Root] = owner;
	}

	/// <summary>
	/// A spot on an 8-column grid of <paramref name="cell"/>-sized cells at <paramref name="origin"/>:
	/// where the crowd world puts owner <paramref name="index"/>'s plot (owner 0 at the origin, the
	/// next one to its right, wrapping to the next row).
	/// </summary>
	public static Vector3 Grid( Vector3 origin, int columns, Vector3 cell, int index )
		=> origin + new Vector3( cell.x * (index % columns), cell.y * (index / columns), 0f );

	/// <summary>
	/// The root among <paramref name="roots"/> named <paramref name="name"/>, or null.
	/// </summary>
	public static GameObject Named( IEnumerable<GameObject> roots, string name ) => roots.FirstOrDefault( x => x.IsValid() && x.Name == BlueprintOwners.HierarchyName( Connection.Local, name ) );

	/// <summary>
	/// The Circuit component on the root named <paramref name="name"/>, or null.
	/// </summary>
	public static CircuitComponent CircuitOn( IEnumerable<GameObject> roots, string name ) => Named( roots, name )?.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );

	/// <summary>
	/// Starts a new Circuit tick (so the loop guard doesn't hold the evaluation back) and puts
	/// <paramref name="value"/> into an input as a wire would.
	/// </summary>
	public static void Feed( CircuitComponent component, string input, CircuitValue value )
	{
		CircuitSystem.Step( 0 );
		if ( component.Accept( input, value ) ) CircuitSystem.InputChanged( component );
	}

	/// <summary>
	/// An output as a number (NaN when there's no such output).
	/// </summary>
	public static double Number( CircuitComponent component, string output = "Out" ) => component?.Output( output )?.Number ?? double.NaN;

	/// <summary>
	/// An output as on or off.
	/// </summary>
	public static bool Bool( CircuitComponent component, string output = "Out" ) => component?.Output( output )?.IsOn ?? false;

	/// <summary>
	/// True when every object in <paramref name="objects"/> was removed.
	/// </summary>
	public static bool AllGone( IEnumerable<GameObject> objects ) => objects.All( x => !x.IsValid() || x.IsDestroyed );

	/// <summary>
	/// True when every object in <paramref name="objects"/> is still there.
	/// </summary>
	public static bool AllThere( IEnumerable<GameObject> objects ) => objects.All( x => x.IsValid() && !x.IsDestroyed );

	/// <summary>
	/// Remembers <paramref name="objects"/> for cleanup.
	/// </summary>
	public void Track( IEnumerable<GameObject> objects ) => made.AddRange( objects.Where( x => x is not null ) );

	/// <summary>
	/// Removes everything this test made, forgets the caller's Blueprint and Stack state and puts every
	/// policy value the rig or the test changed back.
	/// </summary>
	public void Clean()
	{
		BlueprintPasteDriver.StopAll( Game.ActiveScene );
		BlueprintCallers.Forget( Connection.Local );
		StackServerHost.Clear( Game.ActiveScene );

		foreach ( var go in made )
		{
			if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
		}

		made.Clear();
		CircuitSystem.State().UndoTokens.Clear();
		CircuitSystem.Prune();

		// Every listed Align undo marker, the hidden root they hang under and the index, together.
		AlignServerHost.Undo().Clear();

		// Roots the index no longer knows (left by earlier script reloads) sit at the top of the scene:
		// one pass over its top-level objects, not a walk of the whole scene.
		var scene = Game.ActiveScene;
		if ( scene is not null )
		{
			foreach ( var child in scene.Children.ToList() )
			{
				if ( child.IsValid() && !child.IsDestroyed && child.Tags.Has( "align_undo" ) ) child.DestroyImmediate();
			}
		}

		BlueprintPolicy.Current().Reset();
		StackServerHost.Policy().Reset();
		CircuitChipPolicy.Current().Reset();

		// The test seams, whatever a test (or an earlier one) left in them.
		CircuitOwners.Clear();
		BlueprintOwners.Clear();
		StackOwners.Clear();
		AlignOwners.Clear();

		// Queued removal roots (an undo nobody drained) go now, so nothing pends into the next test.
		CircuitRemoval.Flush();
		BlueprintRemoval.Flush();
		StackRemoval.Flush();

		// A driven clock never outlives the test that set it.
		CircuitClock.State().Override = null;
		BlueprintClock.State().Override = null;
		StackClock.State().Override = null;
		AlignClock.State().Override = null;

		var circuit = CircuitPolicy.Current();
		circuit.SpawnsPerSecond = circuitSpawns;
		circuit.LinksPerSecond = circuitLinks;
		circuit.MaxWiresPerComponent = circuitWires;
		circuit.MaxComponentsPerPlayer = circuitComponents;
		CircuitLimits.Reset();

		var align = AlignServerHost.Policy();
		align.MaxRequestsPerSecond = alignRate;
		align.MaxRequestsPerTickTotal = alignTickTotal;
		align.RequestsMsPerTick = alignTickMs;
		align.MaxMoveDistance = alignMove;
		align.MaxUndoMarkers = alignMarkers;
		AlignServerHost.Rate().Clear();
	}
}
