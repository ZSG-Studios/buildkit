/// <summary>
/// String: Out = Text with every Find replaced by With. Case matters; an empty Find changes nothing.
/// </summary>
[Title( "#circuit.gate.string_replace" ), Icon( "find_replace" )]
public sealed class CircuitStringReplaceGate : CircuitComponent
{
	readonly CircuitTypedInput typedFind = new();

	/// <summary>Find while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.find" )]
	public string FindValue { get => typedFind.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedFind.Type( this, "Find", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedWith = new();

	/// <summary>With while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.with" )]
	public string WithValue { get => typedWith.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedWith.Type( this, "With", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedText = new();

	/// <summary>Text while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.text" )]
	public string TextValue { get => typedText.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedText.Type( this, "Text", value ) ) Refresh(); } }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Text", CircuitType.String );
		ports.Input( "Find", CircuitType.String );
		ports.Input( "With", CircuitType.String );
		ports.Output( "Out", CircuitType.String );
	}

	protected override void Evaluate()
	{
		typedText.Apply( this, "Text" );
		typedFind.Apply( this, "Find" );
		typedWith.Apply( this, "With" );
		var text = Text( "Text" );
		var find = Text( "Find" );
		Set( "Out", find.Length == 0 ? text : text.Replace( find, Text( "With" ), StringComparison.Ordinal ) );
	}
}
