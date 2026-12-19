/// <summary>
/// String: Out = how many characters A has. Out is also a Sandbox signal output.
/// </summary>
[Title( "#circuit.gate.string_length" ), Icon( "format_size" )]
public sealed class CircuitStringLengthGate : CircuitComponent
{
	/// <summary>
	/// The length, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.String );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Set( "Out", (double)Text( "A" ).Length );
}
