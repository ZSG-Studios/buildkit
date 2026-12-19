/// <summary>
/// A gate that combines two numbers: A, B → Out. Each gate overrides <see cref="Compute"/>.
/// A, B and Out are also Sandbox signal ports.
/// </summary>
[Hide]
public class CircuitBinaryNumberGate : CircuitComponent
{
	/// <summary>
	/// Input A, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float A { get => (float)Number( "A" ); set => Receive( "A", value ); }

	/// <summary>
	/// Input B, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float B { get => (float)Number( "B" ); set => Receive( "B", value ); }

	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Number );
		ports.Input( "B", CircuitType.Number );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Set( "Out", Compute( Number( "A" ), Number( "B" ) ) );

	/// <summary>
	/// The result for <paramref name="a"/> and <paramref name="b"/>.
	/// </summary>
	protected virtual double Compute( double a, double b ) => a;
}
