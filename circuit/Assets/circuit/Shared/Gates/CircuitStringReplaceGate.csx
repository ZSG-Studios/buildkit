/// <summary>
/// String: Out = Text with every Find replaced by With. Case matters; an empty Find changes nothing.
/// </summary>
[Title( "#circuit.gate.string_replace" ), Icon( "find_replace" )]
public sealed class CircuitStringReplaceGate : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Text", CircuitType.String );
		ports.Input( "Find", CircuitType.String );
		ports.Input( "With", CircuitType.String );
		ports.Output( "Out", CircuitType.String );
	}

	protected override void Evaluate()
	{
		var text = Text( "Text" );
		var find = Text( "Find" );
		Set( "Out", find.Length == 0 ? text : text.Replace( find, Text( "With" ), StringComparison.Ordinal ) );
	}
}
