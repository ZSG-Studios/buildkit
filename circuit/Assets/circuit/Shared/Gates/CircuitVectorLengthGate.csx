/// <summary>
/// Vector: Out = the length of A. Out is also a Sandbox signal output.
/// </summary>
[Title( "#circuit.gate.vector_length" ), Icon( "straighten" )]
public sealed class CircuitVectorLengthGate : CircuitComponent
{
	/// <summary>
	/// The length, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Vector );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Set( "Out", (double)Vector( "A" ).Length );
}
