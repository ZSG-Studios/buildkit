/// <summary>
/// Out is on when A doesn't equal B.
/// </summary>
[Title( "#circuit.gate.not_equal" ), Icon( "code_off" )]
public sealed class CircuitNotEqualGate : CircuitCompareGate
{
	protected override bool Compare( double a, double b ) => a != b;
}
