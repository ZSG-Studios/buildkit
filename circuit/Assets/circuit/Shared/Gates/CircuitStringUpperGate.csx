/// <summary>
/// String: Out = A in capitals.
/// </summary>
[Title( "#circuit.gate.string_upper" ), Icon( "text_increase" )]
public sealed class CircuitStringUpperGate : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.String );
		ports.Output( "Out", CircuitType.String );
	}

	protected override void Evaluate() => Set( "Out", Text( "A" ).ToUpperInvariant() );
}
