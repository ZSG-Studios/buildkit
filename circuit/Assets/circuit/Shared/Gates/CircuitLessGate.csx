/// <summary>
/// Out is on when A is less than B.
/// </summary>
[Title( "#circuit.gate.less" ), Icon( "chevron_left" )]
public sealed class CircuitLessGate : CircuitCompareGate
{
	protected override bool Compare( double a, double b ) => a < b;
}
