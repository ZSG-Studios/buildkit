/// <summary>
/// Out = the square root of A, or 0 when A is negative.
/// </summary>
[Title( "#circuit.gate.sqrt" ), Icon( "functions" )]
public sealed class CircuitSqrtGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => a < 0 ? 0 : Math.Sqrt( a );
}
