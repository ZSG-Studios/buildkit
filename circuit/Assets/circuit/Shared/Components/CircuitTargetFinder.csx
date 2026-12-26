/// <summary>Which of the targets in range is the Target.</summary>
public enum CircuitFinderPick
{
	[Title( "#circuit.choice.pick.nearest" )] Nearest,
	[Title( "#circuit.choice.pick.farthest" )] Farthest,
	[Title( "#circuit.choice.pick.health" )] LowestHealth
}

// One candidate of a finder's look. A class: a tuple in a script fails the whole build.
public sealed class CircuitFinderTarget
{
	public GameObject Root;
	public float Distance;
	public float Score;
}

/// <summary>
/// Sensor: finds players, props or NPCs within its range (each kind can be turned on or off)
/// and reports the nearest, farthest or weakest one, where it is, how far, how many there are
/// and the list of them. A wired Filter decides which players count. It looks the policy's
/// FinderScansPerSecond times a second, within FinderMaxRange and the physics query budget, and
/// keeps its outputs in between. Its own contraption
/// and the parts wired to it are never targets. Found, Distance and Count are also Sandbox signal outputs.
/// </summary>
[Title( "#circuit.component.target_finder" ), Icon( "gps_fixed" )]
public sealed class CircuitTargetFinder : CircuitComponent
{
	float range = 512;
	bool players = true;
	bool ownThroughWalls;
	[Property, ClientEditable, Title( "#circuit.setting.through_walls" )]
	public bool ThroughWalls { get => ownThroughWalls; set { if ( MayEditSettings( Rpc.Caller ) ) ownThroughWalls = value; } }

	bool ownTraceOnly;
	/// <summary>Look along a beam out of its face, like a ranger, in place of all around.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.trace_only" )]
	public bool TraceOnly { get => ownTraceOnly; set { if ( MayEditSettings( Rpc.Caller ) ) ownTraceOnly = value; } }
	bool props = true;
	double scannedAt = double.NegativeInfinity;
	readonly HashSet<GameObject> seen = new();
	double gatheredAt = double.NegativeInfinity;
	readonly CircuitMechanismAssembly assembly = new();
	readonly CircuitWiredParts wired = new();

	/// <summary>
	/// How far it looks, in units (within the policy's MaxRange).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.range" ), Range( 1, 4096 )]
	public float Range
	{
		get => range;
		set { if ( MayEditSettings( Rpc.Caller ) ) range = Clean( value, 1, 4096, 512 ); }
	}

	/// <summary>
	/// Whether players count as targets.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.players" )]
	public bool Players
	{
		get => players;
		set { if ( MayEditSettings( Rpc.Caller ) ) players = value; }
	}

	/// <summary>
	/// Whether props (anything with physics) count as targets.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.props" )]
	public bool Props
	{
		get => props;
		set { if ( MayEditSettings( Rpc.Caller ) ) props = value; }
	}

	bool ownNpcs;
	/// <summary>
	/// Whether NPCs count as targets of their own, with or without Props.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.npcs" )]
	public bool Npcs { get => ownNpcs; set { if ( MayEditSettings( Rpc.Caller ) ) ownNpcs = value; } }

	CircuitFinderPick ownPick;
	[Property, ClientEditable, Title( "#circuit.setting.pick" )]
	public CircuitFinderPick Pick { get => ownPick; set { if ( MayEditSettings( Rpc.Caller ) ) ownPick = value; } }

	/// <summary>The most entries the Targets list carries. Count still counts them all.</summary>
	public const int MaxTargets = 32;
	readonly List<CircuitFinderTarget> targets = new();
	readonly List<GameObject> listed = new();

	/// <summary>
	/// Whether something was found, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Found { get; set; } = new();

	/// <summary>
	/// How far the nearest target is, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Distance { get; set; } = new();

	/// <summary>
	/// How many targets are in range, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Count { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Found", CircuitType.Bool, native: true );
		ports.Output( "Target", CircuitType.Entity );
		ports.Output( "Position", CircuitType.Vector );
		ports.Output( "Distance", CircuitType.Number, native: true );
		ports.Output( "Count", CircuitType.Number, native: true );
		ports.Output( "Targets", CircuitType.Array );
		ports.Input( "On", CircuitType.Bool );
		ports.Setting( "Range", CircuitType.Number );
		ports.Input( "Filter", CircuitType.Entity );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "Found": return Found;
			case "Distance": return Distance;
			case "Count": return Count;
			default: return null;
		}
	}

	protected override void Think( float delta )
	{
		var now = Time.NowDouble;
		if ( !RateDue( scannedAt, now, CircuitHost.Limits().FinderScansPerSecond ) || !MayQuery() ) return;

		scannedAt = now;
		Search();
	}

	protected override void Evaluate()
	{
		// Turning it off clears the readings at once, without waiting for the next look.
		if ( Networking.IsHost && IsWired( "On" ) && !Bool( "On" ) ) Report( null, 0, 0 );
	}

	/// <summary>
	/// Whether a tick at <paramref name="now"/> should look again: the policy's FinderScansPerSecond
	/// allows one look per 1/rate seconds (0 or less: every tick). Records the look when it's due.
	/// </summary>
	public bool Due( double now )
	{
		if ( !RateDue( scannedAt, now, CircuitHost.Limits().FinderScansPerSecond ) ) return false;

		scannedAt = now;
		return true;
	}

	/// <summary>
	/// Whether <paramref name="root"/> counts as a target with the current settings. The cheap
	/// checks on the root itself come before any walk of its descendants.
	/// </summary>
	public bool Wants( GameObject root ) => Category( root ) != 0;

	// 0 excluded, 1 player, 2 physics prop, 3 NPC. Classify each candidate only once.
	int Category( GameObject root )
	{
		if ( !root.IsValid() || root == GameObject.Root || ToolMode.IsWorldObject( root ) ) return 0;
		if ( root == CircuitPhysics.Welded( this )?.Root ) return 0;

		var isPlayer = root.Tags.Has( "player" ) || root.Components.Get<Player>( FindMode.EverythingInSelf ) is not null
			|| root.Components.Get<Player>( FindMode.EverythingInDescendants ) is not null;
		if ( isPlayer ) return Players ? 1 : 0;
		if ( Npcs && root.Components.Get<BaseNpc>( FindMode.EverythingInSelfAndDescendants ) is not null ) return 3;
		if ( !Props ) return 0;

		var physics = root.Components.Get<Rigidbody>( FindMode.EverythingInSelf ) is not null
			|| root.Components.Get<Rigidbody>( FindMode.EverythingInDescendants ) is not null;
		return physics && !Own( root ) ? 2 : 0;
	}

	// Every part has physics, so without this the Speaker wired to Found would itself keep Found on.
	// Joints and wires seldom change, and following them costs more than a look: once a second.
	bool Own( GameObject root )
	{
		var now = Time.NowDouble;
		if ( RateDue( gatheredAt, now, 1 ) )
		{
			gatheredAt = now;
			assembly.Collect( GameObject );
			wired.Collect( this );
		}
		return wired.Has( root ) || assembly.Excludes( root );
	}

	protected override void OnDisabled()
	{
		assembly.Clear();
		wired.Clear();
		gatheredAt = double.NegativeInfinity;
		base.OnDisabled();
	}

	// A player the Filter refuses is not a target at all. Props and NPCs are not filtered.
	bool Admits( GameObject root, int category ) => category != 1 || FilterAllows( "Filter", root );

	// What has no health sorts last when the weakest is wanted.
	static float Weakness( GameObject root )
	{
		var health = CircuitSensorRead.Health( root );
		return health > 0 ? health : float.MaxValue;
	}

	/// <summary>
	/// How far the finder looks: its Range, or the number wired into it, capped by FinderMaxRange.
	/// </summary>
	public float Reach
	{
		get
		{
			var most = CircuitHost.Limits().FinderMaxRange;
			var wanted = Clean( SettingNumber( "Range", Range ), 1, 4096, 512 );
			return CircuitPhysics.Range( most > 0 ? Math.Min( wanted, most ) : wanted );
		}
	}

	// Only what the beam touches first counts, so walls always block it.
	void SearchBeam( float reach )
	{
		var trace = CircuitPhysics.Beam( this, reach );
		var root = trace.Hit ? trace.GameObject?.Root : null;
		var category = Category( root );
		if ( category == 0 || !Admits( root, category ) ) root = null;

		targets.Clear();
		if ( root is not null ) targets.Add( new CircuitFinderTarget { Root = root, Distance = trace.Distance } );
		Report( root, root is null ? 0 : trace.Distance, targets.Count );
	}

	/// <summary>
	/// Looks for targets now and sets the outputs. Host only.
	/// </summary>
	public void Search()
	{
		if ( IsWired( "On" ) && !Bool( "On" ) )
		{
			targets.Clear();
			Report( null, 0, 0 );
			return;
		}
		var reach = Reach;
		if ( TraceOnly )
		{
			SearchBeam( reach );
			return;
		}
		var origin = WorldPosition;
		targets.Clear();
		seen.Clear();
		var limits = CircuitHost.Limits();
		bool exhausted = false;

		foreach ( var found in Scene.FindInPhysics( new Sphere( origin, reach ) ) )
		{
			var root = found?.Root;
			if ( root is null || !seen.Add( root ) ) continue;
			var category = Category( root );
			if ( category == 0 || !Admits( root, category ) ) continue;

			var distance = root.WorldPosition.Distance( origin );
			if ( distance > reach ) continue;
			if ( !ThroughWalls || !(category == 1 ? limits.AllowHiddenPlayers : limits.AllowHiddenProps) )
			{
				// Never infer visibility from an unchecked ray. Another class may need no ray.
				if ( exhausted ) continue;
				if ( !MayQuery() )
				{
					if ( !ThroughWalls || !(limits.AllowHiddenPlayers || limits.AllowHiddenProps) ) break;
					exhausted = true;
					continue;
				}
				var trace = Scene.Trace.Ray( origin, root.WorldPosition ).IgnoreGameObjectHierarchy( GameObject ).Run();
				if ( trace.StartedSolid || trace.Hit && trace.GameObject?.Root != root ) continue;
			}

			var score = Pick == CircuitFinderPick.Farthest ? -distance : Pick == CircuitFinderPick.LowestHealth ? Weakness( root ) : distance;
			targets.Add( new CircuitFinderTarget { Root = root, Distance = distance, Score = score } );
		}

		// Best first; the nearer of two equals.
		targets.Sort( ( a, b ) => a.Score != b.Score ? a.Score.CompareTo( b.Score ) : a.Distance.CompareTo( b.Distance ) );
		var best = targets.Count > 0 ? targets[0] : null;
		Report( best?.Root, best?.Distance ?? 0, targets.Count );
	}

	void Report( GameObject target, float distance, int count )
	{
		if ( target is null && count == 0 ) targets.Clear();
		Set( "Found", target is not null );
		Set( "Target", CircuitValue.Of( target ) );
		Set( "Position", target?.WorldPosition ?? Vector3.Zero );
		Set( "Distance", target is null ? 0.0 : (double)distance );
		Set( "Count", (double)count );

		var same = listed.Count == Math.Min( targets.Count, MaxTargets );
		for ( var i = 0; same && i < listed.Count; i++ ) same = listed[i] == targets[i].Root;
		if ( same ) return;
		listed.Clear();
		for ( var i = 0; i < targets.Count && i < MaxTargets; i++ ) listed.Add( targets[i].Root );
		Set( "Targets", CircuitValue.ArrayOf( listed.Select( x => CircuitValue.Of( x ) ) ) );
	}
}
