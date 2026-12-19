/// <summary>
/// Sensor: finds the nearest player or prop within its range (each kind can be turned
/// off) and reports it, where it is, how far, and how many there are. It looks the policy's
/// FinderScansPerSecond times a second, within FinderMaxRange and the physics query budget, and
/// keeps its outputs in between. Its own contraption is never
/// a target. Found, Distance and Count are also Sandbox signal outputs.
/// </summary>
[Title( "#circuit.component.target_finder" ), Icon( "gps_fixed" )]
public sealed class CircuitTargetFinder : CircuitComponent
{
	float range = 512;
	bool players = true;
	bool props = true;
	double scannedAt = double.NegativeInfinity;
	readonly HashSet<GameObject> seen = new();

	/// <summary>
	/// How far it looks, in units (within the policy's MaxRange).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.range" ), Range( 1, 4096 )]
	public float Range
	{
		get => range;
		set => range = Clean( value, 1, 4096, 512 );
	}

	/// <summary>
	/// Whether players count as targets.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.players" )]
	public bool Players
	{
		get => players;
		set => players = value;
	}

	/// <summary>
	/// Whether props (anything with physics) count as targets.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.props" )]
	public bool Props
	{
		get => props;
		set => props = value;
	}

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
	public bool Wants( GameObject root )
	{
		if ( !root.IsValid() || root == GameObject.Root || ToolMode.IsWorldObject( root ) ) return false;
		if ( root == CircuitPhysics.Welded( this )?.Root ) return false;

		var isPlayer = root.Tags.Has( "player" ) || root.Components.Get<Player>( FindMode.EverythingInSelf ) is not null
			|| root.Components.Get<Player>( FindMode.EverythingInDescendants ) is not null;
		if ( isPlayer ) return Players;
		if ( !Props ) return false;

		return root.Components.Get<Rigidbody>( FindMode.EverythingInSelf ) is not null
			|| root.Components.Get<Rigidbody>( FindMode.EverythingInDescendants ) is not null;
	}

	/// <summary>
	/// How far the finder looks: its Range, capped by FinderMaxRange.
	/// </summary>
	public float Reach
	{
		get
		{
			var most = CircuitHost.Limits().FinderMaxRange;
			return CircuitPhysics.Range( most > 0 ? Math.Min( Range, most ) : Range );
		}
	}

	/// <summary>
	/// Looks for targets now and sets the outputs. Host only.
	/// </summary>
	public void Search()
	{
		var reach = Reach;
		var origin = WorldPosition;
		GameObject nearest = null;
		var best = float.MaxValue;
		var count = 0;
		seen.Clear();

		foreach ( var found in Scene.FindInPhysics( new Sphere( origin, reach ) ) )
		{
			var root = found?.Root;
			if ( root is null || !seen.Add( root ) || !Wants( root ) ) continue;

			var distance = root.WorldPosition.Distance( origin );
			if ( distance > reach ) continue;

			count++;
			if ( distance >= best ) continue;

			best = distance;
			nearest = root;
		}

		Set( "Found", nearest is not null );
		Set( "Target", CircuitValue.Of( nearest ) );
		Set( "Position", nearest?.WorldPosition ?? Vector3.Zero );
		Set( "Distance", nearest is null ? 0.0 : (double)best );
		Set( "Count", (double)count );
	}
}
