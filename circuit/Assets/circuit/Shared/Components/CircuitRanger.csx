/// <summary>
/// Sensor: a beam straight out of its face, traced up to RangerTracesPerSecond times a second
/// (within the physics query budget; its outputs keep the last trace in between). It reports whether the beam hit
/// something within range, how far, where, the surface's normal and what it hit. The Range input
/// overrides its setting while above 0; both stay within the policy's MaxRange. Hit and Distance
/// are also Sandbox signal outputs.
/// </summary>
[Title( "#circuit.component.ranger" ), Icon( "straighten" )]
public sealed class CircuitRanger : CircuitComponent
{
	float range = 256;
	double tracedAt = double.NegativeInfinity;

	/// <summary>
	/// How far it looks while the Range input is 0, in units.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.range" ), Range( 1, 4096 )]
	public float Range
	{
		get => range;
		set { if ( MayEditSettings( Rpc.Caller ) ) range = Clean( value, 1, 4096, 256 ); }
	}

	/// <summary>
	/// Whether the beam hits something, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Hit { get; set; } = new();

	/// <summary>
	/// How far away the hit is (0 with no hit), as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Distance { get; set; } = new();

	public override bool Thinks => true;

	/// <summary>
	/// How far it looks now: the Range input while above 0, else its setting, within MaxRange.
	/// </summary>
	public float Reach => CircuitPhysics.Range( Number( "Range" ) > 0 ? (float)Number( "Range" ) : Range );

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Range", CircuitType.Number );
		ports.Output( "Hit", CircuitType.Bool, native: true );
		ports.Output( "Distance", CircuitType.Number, native: true );
		ports.Output( "Position", CircuitType.Vector );
		ports.Output( "Normal", CircuitType.Vector );
		ports.Output( "Entity", CircuitType.Entity );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Hit" ) return Hit;
		if ( id == "Distance" ) return Distance;
		return null;
	}

	/// <summary>
	/// Whether a tick at <paramref name="now"/> should trace again (the policy's
	/// RangerTracesPerSecond; 0 or less: every tick). Records the trace when it's due.
	/// </summary>
	public bool Due( double now )
	{
		if ( !RateDue( tracedAt, now, CircuitHost.Limits().RangerTracesPerSecond ) ) return false;

		tracedAt = now;
		return true;
	}

	protected override void Think( float delta )
	{
		var now = Time.NowDouble;
		if ( !RateDue( tracedAt, now, CircuitHost.Limits().RangerTracesPerSecond ) || !MayQuery() ) return;

		tracedAt = now;
		Measure();
	}

	/// <summary>
	/// Traces the beam now and sets the outputs. Host only.
	/// </summary>
	public void Measure()
	{
		var trace = CircuitPhysics.Beam( this, Reach );
		var hit = trace.Hit;

		Set( "Hit", hit );
		Set( "Distance", hit ? (double)trace.Distance : 0.0 );
		Set( "Position", hit ? trace.HitPosition : Vector3.Zero );
		Set( "Normal", hit ? trace.Normal : Vector3.Zero );
		Set( "Entity", CircuitValue.Of( (GameObject)(hit ? trace.GameObject : null) ) );
	}
}
