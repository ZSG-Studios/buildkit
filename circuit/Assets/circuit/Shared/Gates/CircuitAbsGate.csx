/// <summary>
/// Out = A without its sign.
/// </summary>
[Title( "#circuit.gate.abs" ), Icon( "unfold_less" )]
public sealed class CircuitAbsGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Abs( a );
}
