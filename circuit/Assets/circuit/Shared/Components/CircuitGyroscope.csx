/// <summary>
/// Sensor: which way it faces in the world, every tick, in degrees. Pitch, Yaw and Roll are also
/// Sandbox signal outputs.
/// </summary>
[Title( "#circuit.component.gyroscope" ), Icon( "explore" )]
public sealed class CircuitGyroscope : CircuitComponent
{
	/// <summary>
	/// The pitch, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Pitch { get; set; } = new();

	/// <summary>
	/// The yaw, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Yaw { get; set; } = new();

	/// <summary>
	/// The roll, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Roll { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Angle", CircuitType.Angle );
		ports.Output( "Pitch", CircuitType.Number, native: true );
		ports.Output( "Yaw", CircuitType.Number, native: true );
		ports.Output( "Roll", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "Pitch": return Pitch;
			case "Yaw": return Yaw;
			case "Roll": return Roll;
			default: return null;
		}
	}

	protected override void Evaluate() => Measure();

	protected override void Think( float delta ) => Measure();

	void Measure()
	{
		var angles = WorldRotation.Angles();
		Set( "Angle", angles );
		Set( "Pitch", (double)angles.pitch );
		Set( "Yaw", (double)angles.yaw );
		Set( "Roll", (double)angles.roll );
	}
}
