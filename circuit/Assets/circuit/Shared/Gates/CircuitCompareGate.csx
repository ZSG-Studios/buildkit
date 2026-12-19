/// <summary>
/// A gate that compares two numbers: A, B → Out (on or off). Each gate overrides <see cref="Compare"/>.
/// A, B and Out are also Sandbox signal ports.
/// </summary>
[Hide]
public class CircuitCompareGate : CircuitComponent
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
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Number );
		ports.Input( "B", CircuitType.Number );
		ports.Output( "Out", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Set( "Out", Compare( Number( "A" ), Number( "B" ) ) );

	/// <summary>
	/// Whether <paramref name="a"/> and <paramref name="b"/> pass the comparison.
	/// </summary>
	protected virtual bool Compare( double a, double b ) => false;
}
