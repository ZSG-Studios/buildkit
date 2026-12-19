/// <summary>
/// Out = tangent of A degrees.
/// </summary>
[Title( "#circuit.gate.tan" ), Icon( "show_chart" )]
public sealed class CircuitTanGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Tan( a * Math.PI / 180 );
}
