/// <summary>
/// Out is on when A is off. A and Out are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.not" ), Icon( "block" )]
public sealed class CircuitNotGate : CircuitComponent
{
	/// <summary>
	/// Input A, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool A { get => Bool( "A" ); set => Receive( "A", value ); }

	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Set( "Out", !Bool( "A" ) );
}
