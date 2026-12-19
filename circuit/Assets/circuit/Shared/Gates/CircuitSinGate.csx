/// <summary>
/// Out = sine of A degrees.
/// </summary>
[Title( "#circuit.gate.sin" ), Icon( "show_chart" )]
public sealed class CircuitSinGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Sin( a * Math.PI / 180 );
}
