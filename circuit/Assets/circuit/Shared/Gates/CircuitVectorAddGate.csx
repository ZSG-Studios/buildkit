/// <summary>
/// Out = A + B, as vectors.
/// </summary>
[Title( "#circuit.gate.vector_add" ), Icon( "add_circle" )]
public sealed class CircuitVectorAddGate : CircuitBinaryVectorGate
{
	protected override Vector3 Compute( Vector3 a, Vector3 b ) => a + b;
}
