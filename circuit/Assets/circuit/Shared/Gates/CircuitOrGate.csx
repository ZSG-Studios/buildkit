/// <summary>
/// Out is on when A or B (or both) is on.
/// </summary>
[Title( "#circuit.gate.or" ), Icon( "join_full" )]
public sealed class CircuitOrGate : CircuitExpandableLogicGate
{
	protected override bool Combine( bool a, bool b ) => a || b;
}
