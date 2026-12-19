/// <summary>
/// Out = A to the power B (0 when that isn't a real number).
/// </summary>
[Title( "#circuit.gate.power" ), Icon( "superscript" )]
public sealed class CircuitPowerGate : CircuitBinaryNumberGate
{
	protected override double Compute( double a, double b ) => Math.Pow( a, b );
}
