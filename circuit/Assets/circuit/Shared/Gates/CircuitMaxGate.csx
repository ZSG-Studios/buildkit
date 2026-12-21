/// <summary>
/// Out = the larger of A and B.
/// </summary>
[Title( "#circuit.gate.max" ), Icon( "north" )]
public sealed class CircuitMaxGate : CircuitExpandableNumberGate
{
	protected override double Compute( double a, double b ) => Math.Max( a, b );
}
