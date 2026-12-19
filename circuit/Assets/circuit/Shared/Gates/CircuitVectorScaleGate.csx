/// <summary>
/// Vector: Out = Vector × Scale. Scale is also a Sandbox signal input.
/// </summary>
[Title( "#circuit.gate.vector_scale" ), Icon( "zoom_out_map" )]
public sealed class CircuitVectorScaleGate : CircuitComponent
{
	/// <summary>
	/// The multiplier, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Scale { get => (float)Number( "Scale" ); set => Receive( "Scale", value ); }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Vector", CircuitType.Vector );
		ports.Input( "Scale", CircuitType.Number );
		ports.Output( "Out", CircuitType.Vector );
	}

	protected override void Evaluate() => Set( "Out", Vector( "Vector" ) * (float)Number( "Scale" ) );
}
