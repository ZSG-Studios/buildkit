/// <summary>
/// Vector: Out = A scaled to length 1, or zero when A is zero.
/// </summary>
[Title( "#circuit.gate.vector_normalize" ), Icon( "north_east" )]
public sealed class CircuitVectorNormalizeGate : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Vector );
		ports.Output( "Out", CircuitType.Vector );
	}

	protected override void Evaluate()
	{
		var vector = Vector( "A" );
		Set( "Out", vector.Length > 0 ? vector / vector.Length : Vector3.Zero );
	}
}
