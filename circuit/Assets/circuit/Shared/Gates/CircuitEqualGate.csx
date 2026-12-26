/// <summary>
/// Out is on when A equals B: numbers, on/off, text, vectors, players, things or lists.
/// </summary>
[Title( "#circuit.gate.equal" ), Icon( "drag_handle" )]
public sealed class CircuitEqualGate : CircuitCompareGate
{
	protected override bool AnyKind => true;
	protected override bool Matches( CircuitValue a, CircuitValue b ) => Alike( a, b );
}
