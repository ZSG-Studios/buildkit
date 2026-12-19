/// <summary>
/// Out = -A.
/// </summary>
[Title( "#circuit.gate.negate" ), Icon( "exposure_neg_1" )]
public sealed class CircuitNegateGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => -a;
}
