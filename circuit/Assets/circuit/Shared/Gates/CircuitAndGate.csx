/// <summary>
/// Out is on when A and B are both on.
/// </summary>
[Title( "#circuit.gate.and" ), Icon( "join_inner" )]
public sealed class CircuitAndGate : CircuitExpandableLogicGate
{
	protected override bool Combine( bool a, bool b ) => a && b;
}
