/// <summary>
/// Selection: Out = Then while Condition is on, otherwise Else. All ports are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.if" ), Icon( "call_split" )]
public sealed class CircuitIfGate : CircuitComponent
{
	/// <summary>
	/// Picks Then while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Condition { get => Bool( "Condition" ); set => Receive( "Condition", value ); }

	/// <summary>
	/// Out while Condition is on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Then { get => (float)Number( "Then" ); set => Receive( "Then", value ); }

	/// <summary>
	/// Out while Condition is off, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Else { get => (float)Number( "Else" ); set => Receive( "Else", value ); }

	/// <summary>
	/// The picked value, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Condition", CircuitType.Bool );
		ports.Input( "Then", CircuitType.Number );
		ports.Input( "Else", CircuitType.Number );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Set( "Out", Bool( "Condition" ) ? Number( "Then" ) : Number( "Else" ) );
}
