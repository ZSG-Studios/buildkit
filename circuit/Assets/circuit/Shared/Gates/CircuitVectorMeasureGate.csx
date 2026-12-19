/// <summary>
/// A gate that measures two vectors: A, B → Out (a number). Each gate overrides <see cref="Measure"/>.
/// Out is also a Sandbox signal output.
/// </summary>
[Hide]
public class CircuitVectorMeasureGate : CircuitComponent
{
	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Vector );
		ports.Input( "B", CircuitType.Vector );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Set( "Out", Measure( Vector( "A" ), Vector( "B" ) ) );

	/// <summary>
	/// The measurement for <paramref name="a"/> and <paramref name="b"/>.
	/// </summary>
	protected virtual double Measure( Vector3 a, Vector3 b ) => 0;
}
