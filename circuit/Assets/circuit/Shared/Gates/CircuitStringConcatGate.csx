/// <summary>
/// String: Out = A followed by B.
/// </summary>
[Title( "#circuit.gate.string_concat" ), Icon( "join_right" )]
public sealed class CircuitStringConcatGate : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.String );
		ports.Input( "B", CircuitType.String );
		ports.Output( "Out", CircuitType.String );
	}

	protected override void Evaluate() => Set( "Out", Text( "A" ) + Text( "B" ) );
}
