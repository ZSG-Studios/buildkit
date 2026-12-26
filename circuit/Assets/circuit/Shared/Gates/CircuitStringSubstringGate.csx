/// <summary>
/// String: Out = Length characters of Text starting at character Start (the first is 1). A
/// Length of 0 or less takes the rest. Parts outside the text are left out. Start and Length
/// are also Sandbox signal inputs.
/// </summary>
[Title( "#circuit.gate.string_substring" ), Icon( "content_cut" )]
public sealed class CircuitStringSubstringGate : CircuitComponent
{
	/// <summary>
	/// Where to start (1 is the first character), as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Start
	{
		get => (float)Number( "Start" );
		set
		{
			var first = typedStart.Fed();
			Receive( "Start", value );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// How many characters (0 or less: the rest), as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Length
	{
		get => (float)Number( "Length" );
		set
		{
			var first = typedLength.Fed();
			Receive( "Length", value );
			if ( first ) Refresh();
		}
	}

	readonly CircuitTypedInput typedStart = new();

	/// <summary>Start while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.start" )]
	public string StartValue { get => typedStart.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedStart.Type( this, "Start", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedLength = new();

	/// <summary>Length while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.length" )]
	public string LengthValue { get => typedLength.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedLength.Type( this, "Length", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedText = new();

	/// <summary>Text while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.text" )]
	public string TextValue { get => typedText.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedText.Type( this, "Text", value ) ) Refresh(); } }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Text", CircuitType.String );
		ports.Input( "Start", CircuitType.Number );
		ports.Input( "Length", CircuitType.Number );
		ports.Output( "Out", CircuitType.String );
	}

	protected override void Evaluate()
	{
		typedText.Apply( this, "Text" );
		typedStart.Apply( this, "Start" );
		typedLength.Apply( this, "Length" );
		var text = Text( "Text" );
		var start = Math.Clamp( (int)Math.Floor( Number( "Start" ) ) - 1, 0, text.Length );
		var length = (int)Math.Floor( Number( "Length" ) );
		var available = text.Length - start;
		var count = length <= 0 ? available : Math.Min( length, available );

		Set( "Out", text.Substring( start, count ) );
	}
}
