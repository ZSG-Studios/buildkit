/// <summary>
/// Out = A - B.
/// </summary>
[Title( "#circuit.gate.subtract" ), Icon( "remove" )]
public sealed class CircuitSubtractGate : CircuitBinaryNumberGate
{
	protected override double Compute( double a, double b ) => a - b;
}
