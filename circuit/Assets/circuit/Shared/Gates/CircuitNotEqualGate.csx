/// <summary>
/// Out is on when A doesn't equal B.
/// </summary>
[Title( "#circuit.gate.not_equal" ), Icon( "code_off" )]
public sealed class CircuitNotEqualGate : CircuitCompareGate
{
	protected override bool AnyKind => true;
	protected override bool Matches( CircuitValue a, CircuitValue b ) => !Alike( a, b );
}
