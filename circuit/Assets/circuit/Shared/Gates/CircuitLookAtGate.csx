/// <summary>
/// Vector: which way to face from A to look at B, as an angle and a direction, and how far apart they are. A and B
/// take a position, an object by its centre or a player by the eyes; the end left unwired is this part itself. Flat
/// only turns, without looking up or down. When an object is gone the last angle stays and Found is off.
/// </summary>
[Title( "#circuit.gate.look_at" ), Icon( "my_location" )]
public sealed class CircuitLookAtGate : CircuitComponent
{
	bool flat;
	bool solved;
	bool wasFlat;
	Vector3 lastFrom;
	Vector3 lastTo;
	double waited;
	// For A and B: the object whose centre was measured, and that centre in its own space.
	readonly GameObject[] measured = new GameObject[2];
	readonly Vector3[] centres = new Vector3[2];

	/// <summary>
	/// Only turn left and right.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.flat" )]
	public bool Flat
	{
		get => flat;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; flat = value; Refresh(); }
	}

	/// <summary>
	/// How far B is from A, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Distance { get; set; } = new();

	/// <summary>
	/// Whether there is something to look at, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Found { get; set; } = new();

	// The part itself may move, and an object may go away without a new position.
	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Vector );
		ports.Input( "B", CircuitType.Vector );
		ports.Setting( "Flat", CircuitType.Bool );
		ports.Output( "Angle", CircuitType.Angle );
		ports.Output( "Direction", CircuitType.Vector );
		ports.Output( "Distance", CircuitType.Number, native: true );
		ports.Output( "Found", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Distance" ) return Distance;
		if ( id == "Found" ) return Found;
		return null;
	}

	protected override void Evaluate() => Solve();

	protected override void Think( float delta )
	{
		waited += delta;
		if ( waited + 0.0001 < CircuitPlace.Interval ) return;

		waited = 0;
		Solve();
	}

	// A wire brings an object as its own position, which is a player's feet or a prop's origin. Go from there to
	// where anybody would aim. Measuring an object is slow, so it is done once, when it becomes the target.
	Vector3 Point( string id, int end )
	{
		var place = Vector( id );
		var wire = WireInto( id );
		if ( wire is null || wire.Combine != CircuitCombine.Single || wire.Source is not CircuitComponent source ) return place;
		var first = source.Output( wire.Output )?.First();
		if ( first is null || first.Type != CircuitType.Entity || !first.Entity.IsValid() ) return place;

		var target = first.Entity;
		var player = target.GetComponent<Player>();
		if ( player.IsValid() )
			return player.Controller.IsValid() ? place + (player.EyeTransform.Position - target.WorldPosition) : place;

		if ( measured[end] != target )
		{
			measured[end] = target;
			centres[end] = target.WorldTransform.PointToLocal( target.GetBounds().Center );
		}
		return place + (target.WorldTransform.PointToWorld( centres[end] ) - target.WorldPosition);
	}

	void Solve()
	{
		var hasA = IsWired( "A" );
		var hasB = IsWired( "B" );
		if ( !hasA && !hasB || CircuitPlace.Lost( this, "A" ) || CircuitPlace.Lost( this, "B" ) )
		{
			Set( "Found", false );
			return;
		}

		var from = hasA ? Point( "A", 0 ) : WorldPosition;
		var to = hasB ? Point( "B", 1 ) : WorldPosition;
		var turnOnly = SettingBool( "Flat", Flat );
		if ( !solved || from != lastFrom || to != lastTo || turnOnly != wasFlat )
		{
			solved = true;
			lastFrom = from;
			lastTo = to;
			wasFlat = turnOnly;
			var way = to - from;
			Set( "Distance", (double)way.Length );
			if ( turnOnly ) way.z = 0;
			// On the same spot there is no direction, so the last one stays.
			if ( !way.IsNearZeroLength )
			{
				Set( "Direction", way.Normal );
				Set( "Angle", Rotation.LookAt( way ).Angles() );
			}
		}
		Set( "Found", true );
	}
}
