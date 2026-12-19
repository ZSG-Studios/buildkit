/// <summary>
/// Out is on when A is greater than B.
/// </summary>
[Title( "#circuit.gate.greater" ), Icon( "chevron_right" )]
public sealed class CircuitGreaterGate : CircuitCompareGate
{
	protected override bool Compare( double a, double b ) => a > b;
}
