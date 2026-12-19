/// <summary>
/// Out = A rounded up.
/// </summary>
[Title( "#circuit.gate.ceil" ), Icon( "vertical_align_top" )]
public sealed class CircuitCeilGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Ceiling( a );
}
