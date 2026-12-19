/// <summary>
/// A gate that combines two vectors: A, B → Out (a vector). Each gate overrides <see cref="Compute"/>.
/// </summary>
[Hide]
public class CircuitBinaryVectorGate : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Vector );
		ports.Input( "B", CircuitType.Vector );
		ports.Output( "Out", CircuitType.Vector );
	}

	protected override void Evaluate() => Set( "Out", Compute( Vector( "A" ), Vector( "B" ) ) );

	/// <summary>
	/// The result for <paramref name="a"/> and <paramref name="b"/>.
	/// </summary>
	protected virtual Vector3 Compute( Vector3 a, Vector3 b ) => a;
}
