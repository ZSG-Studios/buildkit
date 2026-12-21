/// <summary>
/// Out = the smaller of A and B.
/// </summary>
[Title( "#circuit.gate.min" ), Icon( "south" )]
public sealed class CircuitMinGate : CircuitExpandableNumberGate
{
	protected override double Compute( double a, double b ) => Math.Min( a, b );
}
