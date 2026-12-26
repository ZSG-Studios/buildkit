/// <summary>
/// Sensor: how fast it moves, from how far it went since the last tick, in units per second.
/// Velocity is in the world's directions, or its own with "Relative to itself". Speed is also a
/// Sandbox signal output.
/// </summary>
[Title( "#circuit.component.speedometer" ), Icon( "speed" )]
public sealed class CircuitSpeedometer : CircuitComponent
{
	bool relative;
	bool measured;
	Vector3 last;

	/// <summary>
	/// Whether Velocity is in its own directions (forward, left, up) rather than the world's.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => relative;
		set { if ( MayEditSettings( Rpc.Caller ) ) relative = value; }
	}

	/// <summary>
	/// The speed, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Speed { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Speed", CircuitType.Number, native: true );
		ports.Output( "Velocity", CircuitType.Vector );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Speed" ? Speed : null;

	protected override void Think( float delta )
	{
		var position = WorldPosition;
		if ( !measured || delta <= 0 )
		{
			measured = true;
			last = position;
			return;
		}

		var velocity = (position - last) / delta;
		last = position;
		if ( Relative ) velocity = WorldRotation.Inverse * velocity;

		Set( "Velocity", velocity );
		Set( "Speed", (double)velocity.Length );
	}
}
