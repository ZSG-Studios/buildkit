/// <summary>
/// Selection: Out = Then while Condition is yes (see <see cref="CircuitChoiceGate.Yes"/>), otherwise
/// Else. Then and Else take any value, by wire or typed in their settings, and pass it on as it is.
/// </summary>
[Title( "#circuit.gate.if" ), Icon( "call_split" )]
public sealed class CircuitIfGate : CircuitChoiceGate
{
	static readonly string[] choices = { "Then", "Else" };

	string thenValue = "";

	/// <summary>Out while Condition is on and nothing is wired into Then: a number, on, off or text.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.then" )]
	public string ThenValue
	{
		get => thenValue;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			thenValue = CircuitValue.Of( value ?? "" ).Text;
			Refresh();
		}
	}

	string elseValue = "";

	/// <summary>Out while Condition is off and nothing is wired into Else: a number, on, off or text.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.else" )]
	public string ElseValue
	{
		get => elseValue;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			elseValue = CircuitValue.Of( value ?? "" ).Text;
			Refresh();
		}
	}

	/// <summary>
	/// Picks Then while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Condition { get => Bool( "Condition" ); set => Receive( "Condition", value ); }

	/// <summary>
	/// Out while Condition is on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Then { get => (float)Number( "Then" ); set => FromSandbox( "Then", value ); }

	/// <summary>
	/// Out while Condition is off, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Else { get => (float)Number( "Else" ); set => FromSandbox( "Else", value ); }

	/// <summary>
	/// The picked value, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override string[] Choices => choices;

	protected override string Typed( string choice ) => choice == "Then" ? ThenValue : ElseValue;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Any( "Condition", true );
		DefineChoices( ports );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate() => Pass( Yes( Ports.FindInput( "Condition" )?.Value ) ? "Then" : "Else" );
}
