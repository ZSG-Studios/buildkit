/// <summary>
/// Out = A - B, as vectors.
/// </summary>
[Title( "#circuit.gate.vector_subtract" ), Icon( "remove_circle" )]
public sealed class CircuitVectorSubtractGate : CircuitBinaryVectorGate
{
	protected override Vector3 Compute( Vector3 a, Vector3 b ) => a - b;
}
