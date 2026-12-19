/// <summary>
/// Sensor: where it is in the world, every tick. X, Y and Z are also Sandbox signal outputs.
/// </summary>
[Title( "#circuit.component.gps" ), Icon( "my_location" )]
public sealed class CircuitGps : CircuitComponent
{
	/// <summary>
	/// The X coordinate, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput X { get; set; } = new();

	/// <summary>
	/// The Y coordinate, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Y { get; set; } = new();

	/// <summary>
	/// The Z coordinate (height), as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Z { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Position", CircuitType.Vector );
		ports.Output( "X", CircuitType.Number, native: true );
		ports.Output( "Y", CircuitType.Number, native: true );
		ports.Output( "Z", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "X": return X;
			case "Y": return Y;
			case "Z": return Z;
			default: return null;
		}
	}

	protected override void Evaluate() => Measure();

	protected override void Think( float delta ) => Measure();

	void Measure()
	{
		var position = WorldPosition;
		Set( "Position", position );
		Set( "X", (double)position.x );
		Set( "Y", (double)position.y );
		Set( "Z", (double)position.z );
	}
}
