/// <summary>
/// Out = A + B.
/// </summary>
[Title( "#circuit.gate.add" ), Icon( "add" )]
public sealed class CircuitAddGate : CircuitExpandableNumberGate
{
	protected override double Compute( double a, double b ) => a + b;
}
