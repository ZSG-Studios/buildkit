/// <summary>
/// Out is on when A is greater than or equal to B.
/// </summary>
[Title( "#circuit.gate.greater_equal" ), Icon( "chevron_right" )]
public sealed class CircuitGreaterEqualGate : CircuitCompareGate
{
	protected override bool Compare( double a, double b ) => a >= b;
}
