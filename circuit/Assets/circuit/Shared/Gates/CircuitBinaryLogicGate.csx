/// <summary>
/// A gate that combines two on/off inputs: A, B → Out. Each gate overrides <see cref="Combine"/>.
/// A, B and Out are also Sandbox signal ports.
/// </summary>
[Hide]
public class CircuitBinaryLogicGate : CircuitComponent
{
	/// <summary>
	/// Input A, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool A { get => Bool( "A" ); set => Receive( "A", value ); }

	/// <summary>
	/// Input B, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool B { get => Bool( "B" ); set => Receive( "B", value ); }

	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Bool );
		ports.Input( "B", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Set( "Out", Combine( Bool( "A" ), Bool( "B" ) ) );

	/// <summary>
	/// The result for <paramref name="a"/> and <paramref name="b"/>.
	/// </summary>
	protected virtual bool Combine( bool a, bool b ) => false;
}
