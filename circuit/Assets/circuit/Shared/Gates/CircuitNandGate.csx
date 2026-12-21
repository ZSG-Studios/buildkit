/// <summary>
/// Out is off only when A and B are both on.
/// </summary>
[Title( "#circuit.gate.nand" ), Icon( "join_inner" )]
public sealed class CircuitNandGate : CircuitExpandableLogicGate
{
	protected override bool Inverted => true;
	protected override bool Combine( bool a, bool b ) => !(a && b);
}
