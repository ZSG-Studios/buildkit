/// <summary>
/// String: Out is on when A and B are the same text (case matters). Out is also a Sandbox signal output.
/// </summary>
[Title( "#circuit.gate.string_equal" ), Icon( "drag_handle" )]
public sealed class CircuitStringEqualGate : CircuitComponent
{
	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.String );
		ports.Input( "B", CircuitType.String );
		ports.Output( "Out", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Set( "Out", string.Equals( Text( "A" ), Text( "B" ), StringComparison.Ordinal ) );
}
