/// <summary>
/// Out = the angle in degrees whose tangent is A.
/// </summary>
[Title( "#circuit.gate.atan" ), Icon( "show_chart" )]
public sealed class CircuitAtanGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Atan( a ) * 180 / Math.PI;
}
