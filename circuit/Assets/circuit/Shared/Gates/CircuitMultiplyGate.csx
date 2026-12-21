/// <summary>
/// Out = A × B.
/// </summary>
[Title( "#circuit.gate.multiply" ), Icon( "close" )]
public sealed class CircuitMultiplyGate : CircuitExpandableNumberGate
{
	protected override double Compute( double a, double b ) => a * b;
}
