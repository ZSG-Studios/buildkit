/// <summary>
/// Out = A ÷ B, or 0 when B is 0.
/// </summary>
[Title( "#circuit.gate.divide" ), Icon( "percent" )]
public sealed class CircuitDivideGate : CircuitBinaryNumberGate
{
	protected override double Compute( double a, double b ) => b == 0 ? 0 : a / b;
}
