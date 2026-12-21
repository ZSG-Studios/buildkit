/// <summary>
/// Out is on only when A and B are both off.
/// </summary>
[Title( "#circuit.gate.nor" ), Icon( "join_full" )]
public sealed class CircuitNorGate : CircuitExpandableLogicGate
{
	protected override bool Inverted => true;
	protected override bool Combine( bool a, bool b ) => !(a || b);
}
