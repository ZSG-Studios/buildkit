/// <summary>
/// Out = cosine of A degrees.
/// </summary>
[Title( "#circuit.gate.cos" ), Icon( "show_chart" )]
public sealed class CircuitCosGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Cos( a * Math.PI / 180 );
}
