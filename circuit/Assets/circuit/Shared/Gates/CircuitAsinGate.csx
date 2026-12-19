/// <summary>
/// Out = the angle in degrees whose sine is A (A clamped to -1…1).
/// </summary>
[Title( "#circuit.gate.asin" ), Icon( "show_chart" )]
public sealed class CircuitAsinGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Asin( Math.Clamp( a, -1, 1 ) ) * 180 / Math.PI;
}
