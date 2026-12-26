/// <summary>
/// Selection: Out = input at Index (1 picks A, 2 B, 3 C, 4 D; Index is rounded). Any other Index
/// gives nothing. A to D take any value, by wire or typed in their settings, and pass it on as it is.
/// </summary>
[Title( "#circuit.gate.select" ), Icon( "alt_route" )]
public sealed class CircuitSelectGate : CircuitChoiceGate
{
	static readonly string[] choices = { "A", "B", "C", "D" };

	string aValue = "";

	/// <summary>Choice 1 while nothing is wired into A: a number, on, off or text.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.a" )]
	public string AValue
	{
		get => aValue;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			aValue = CircuitValue.Of( value ?? "" ).Text;
			Refresh();
		}
	}

	string bValue = "";

	/// <summary>Choice 2 while nothing is wired into B: a number, on, off or text.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.b" )]
	public string BValue
	{
		get => bValue;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			bValue = CircuitValue.Of( value ?? "" ).Text;
			Refresh();
		}
	}

	string cValue = "";

	/// <summary>Choice 3 while nothing is wired into C: a number, on, off or text.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.c" )]
	public string CValue
	{
		get => cValue;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			cValue = CircuitValue.Of( value ?? "" ).Text;
			Refresh();
		}
	}

	string dValue = "";

	/// <summary>Choice 4 while nothing is wired into D: a number, on, off or text.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.d" )]
	public string DValue
	{
		get => dValue;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			dValue = CircuitValue.Of( value ?? "" ).Text;
			Refresh();
		}
	}

	/// <summary>
	/// Which input to pass on (1…4), as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Index { get => (float)Number( "Index" ); set => Receive( "Index", value ); }

	/// <summary>
	/// Choice 1, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float A { get => (float)Number( "A" ); set => FromSandbox( "A", value ); }

	/// <summary>
	/// Choice 2, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float B { get => (float)Number( "B" ); set => FromSandbox( "B", value ); }

	/// <summary>
	/// Choice 3, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float C { get => (float)Number( "C" ); set => FromSandbox( "C", value ); }

	/// <summary>
	/// Choice 4, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float D { get => (float)Number( "D" ); set => FromSandbox( "D", value ); }

	/// <summary>
	/// The picked value, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override string[] Choices => choices;

	protected override string Typed( string choice ) => choice switch { "A" => AValue, "B" => BValue, "C" => CValue, _ => DValue };

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Index", CircuitType.Number );
		DefineChoices( ports );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		var index = (int)Math.Round( Number( "Index" ), MidpointRounding.AwayFromZero );
		Pass( index >= 1 && index <= choices.Length ? choices[index - 1] : null );
	}
}
