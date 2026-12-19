/// <summary>
/// Out is on when A is less than or equal to B.
/// </summary>
[Title( "#circuit.gate.less_equal" ), Icon( "chevron_left" )]
public sealed class CircuitLessEqualGate : CircuitCompareGate
{
	protected override bool Compare( double a, double b ) => a <= b;
}
