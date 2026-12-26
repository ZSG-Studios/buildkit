/// <summary>
/// String: Out = where Search first appears in Text (the first character is 1), or 0 when it
/// doesn't, or when Search is empty. Case matters. Out is also a Sandbox signal output.
/// </summary>
[Title( "#circuit.gate.string_find" ), Icon( "search" )]
public sealed class CircuitStringFindGate : CircuitComponent
{
	/// <summary>
	/// The position, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	readonly CircuitTypedInput typedSearch = new();

	/// <summary>Search while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.search" )]
	public string SearchValue { get => typedSearch.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedSearch.Type( this, "Search", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedText = new();

	/// <summary>Text while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.text" )]
	public string TextValue { get => typedText.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedText.Type( this, "Text", value ) ) Refresh(); } }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Text", CircuitType.String );
		ports.Input( "Search", CircuitType.String );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		typedText.Apply( this, "Text" );
		typedSearch.Apply( this, "Search" );
		var search = Text( "Search" );
		var index = search.Length == 0 ? -1 : Text( "Text" ).IndexOf( search, StringComparison.Ordinal );
		Set( "Out", (double)(index + 1) );
	}
}
