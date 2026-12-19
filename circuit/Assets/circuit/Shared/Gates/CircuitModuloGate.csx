/// <summary>
/// Out = A mod B, always with B's sign (so -1 mod 3 is 2), or 0 when B is 0.
/// </summary>
[Title( "#circuit.gate.modulo" ), Icon( "percent" )]
public sealed class CircuitModuloGate : CircuitBinaryNumberGate
{
	protected override double Compute( double a, double b ) => b == 0 ? 0 : a - b * Math.Floor( a / b );
}
