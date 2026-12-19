/// <summary>
/// Out = the dot product of A and B.
/// </summary>
[Title( "#circuit.gate.vector_dot" ), Icon( "fiber_manual_record" )]
public sealed class CircuitVectorDotGate : CircuitVectorMeasureGate
{
	protected override double Measure( Vector3 a, Vector3 b ) => Vector3.Dot( a, b );
}
