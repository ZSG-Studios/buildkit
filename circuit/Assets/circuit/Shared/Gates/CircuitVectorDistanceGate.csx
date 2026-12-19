/// <summary>
/// Out = the distance between points A and B.
/// </summary>
[Title( "#circuit.gate.vector_distance" ), Icon( "straighten" )]
public sealed class CircuitVectorDistanceGate : CircuitVectorMeasureGate
{
	protected override double Measure( Vector3 a, Vector3 b ) => a.Distance( b );
}
