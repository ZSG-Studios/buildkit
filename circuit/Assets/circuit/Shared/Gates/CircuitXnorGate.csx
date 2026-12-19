/// <summary>
/// Out is on when A and B are the same.
/// </summary>
[Title( "#circuit.gate.xnor" ), Icon( "join_left" )]
public sealed class CircuitXnorGate : CircuitBinaryLogicGate
{
	protected override bool Combine( bool a, bool b ) => a == b;
}
