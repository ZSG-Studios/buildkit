/// <summary>
/// Out = the cross product of A and B.
/// </summary>
[Title( "#circuit.gate.vector_cross" ), Icon( "close" )]
public sealed class CircuitVectorCrossGate : CircuitBinaryVectorGate
{
	protected override Vector3 Compute( Vector3 a, Vector3 b ) => Vector3.Cross( a, b );
}
