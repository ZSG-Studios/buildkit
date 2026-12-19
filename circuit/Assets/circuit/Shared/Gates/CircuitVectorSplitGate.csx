/// <summary>
/// Vector: X, Y and Z = the parts of In. X, Y and Z are also Sandbox signal outputs.
/// </summary>
[Title( "#circuit.gate.vector_split" ), Icon( "call_split" )]
public sealed class CircuitVectorSplitGate : CircuitComponent
{
	/// <summary>
	/// The X part, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput X { get; set; } = new();

	/// <summary>
	/// The Y part, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Y { get; set; } = new();

	/// <summary>
	/// The Z part, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Z { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "In", CircuitType.Vector );
		ports.Output( "X", CircuitType.Number, native: true );
		ports.Output( "Y", CircuitType.Number, native: true );
		ports.Output( "Z", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "X" ) return X;
		if ( id == "Y" ) return Y;
		if ( id == "Z" ) return Z;
		return null;
	}

	protected override void Evaluate()
	{
		var vector = Vector( "In" );
		Set( "X", (double)vector.x );
		Set( "Y", (double)vector.y );
		Set( "Z", (double)vector.z );
	}
}
