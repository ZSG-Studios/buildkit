/// <summary>
/// String: Out = A in small letters.
/// </summary>
[Title( "#circuit.gate.string_lower" ), Icon( "text_decrease" )]
public sealed class CircuitStringLowerGate : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.String );
		ports.Output( "Out", CircuitType.String );
	}

	protected override void Evaluate() => Set( "Out", Text( "A" ).ToLowerInvariant() );
}
