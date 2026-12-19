/// <summary>
/// Out is on when exactly one of A and B is on.
/// </summary>
[Title( "#circuit.gate.xor" ), Icon( "join_left" )]
public sealed class CircuitXorGate : CircuitBinaryLogicGate
{
	protected override bool Combine( bool a, bool b ) => a != b;
}
