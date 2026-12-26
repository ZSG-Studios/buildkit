/// <summary>
/// Input: a fixed number on Out and a fixed text on Text, both set in its settings. Out is also a
/// Sandbox signal output. A Secret constant keeps both to the host.
/// </summary>
[Title( "#circuit.component.constant" ), Icon( "pin" )]
public sealed class CircuitConstant : CircuitComponent
{
	float number;
	string message = "";
	bool secret;

	/// <summary>
	/// Keeps the number and text on the host: not shown, not sent to players, not saved or copied. Turning
	/// it off clears them, so nothing secret is ever revealed. Its Sandbox signal output stays silent.
	/// Sending the value on to a screen, radio or chip shows it there.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.secret" )]
	[Description( "#circuit.setting.secret.hint" )]
	public bool Secret
	{
		get => secret;
		set
		{
			if ( MayChange( Rpc.Caller ) ) Keep( value );
		}
	}

	// Sandbox lets whoever has access to an object edit its settings, and this one can set a PIN, so the host
	// also checks the caller. Outside a request the caller is the host itself.
	public bool MayChange( Connection caller ) => OwnerOrHost( caller );

	// Secret itself, without asking who: a wire or its undo decides this on the host.
	void Keep( bool value )
	{
		if ( value == secret ) return;
		if ( value )
		{
			if ( Networking.IsHost && Active ) Out.Emit( this, 0f );
		}
		else
		{
			number = 0;
			message = "";
		}
		secret = value;
		Refresh();
	}

	// What could already be read when a wire made this secret, so undoing that wire shows no more.
	float openNumber;
	string openMessage = "";

	/// <summary>The PIN wires players made from this Constant. Host only.</summary>
	public List<CircuitPinFeed> PinFeeds { get; set; } = new();

	/// <summary>Turns Secret on. False when it already is.</summary>
	public bool MakeSecret()
	{
		if ( secret ) return false;
		openNumber = number;
		openMessage = message;
		Keep( true );
		return true;
	}

	/// <summary>Turns Secret off, keeping the value only if it is still the one that could be read before.</summary>
	public void Reopen()
	{
		if ( !secret ) return;
		var same = number == openNumber && message == openMessage;
		Keep( false );
		if ( !same ) return;
		number = openNumber;
		message = openMessage;
		Refresh();
	}

	/// <summary>
	/// The number on Out.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.value" )]
	public float Value
	{
		// Sandbox sends a part's properties to every player, so a secret is never read back through one.
		get => secret ? 0 : number;
		set
		{
			if ( !MayChange( Rpc.Caller ) ) return;
			number = float.IsFinite( value ) ? value : 0;
			Refresh();
		}
	}

	/// <summary>
	/// The text on Text (cut to <see cref="CircuitValue.MaxTextLength"/>).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.text" )]
	public string Message
	{
		get => secret ? "" : message;
		set
		{
			if ( !MayChange( Rpc.Caller ) ) return;
			message = CircuitValue.Of( value ?? "" ).Text;
			Refresh();
		}
	}

	/// <summary>
	/// The number, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Out", CircuitType.Number, native: true );
		ports.Output( "Text", CircuitType.String );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Out" && !secret ? Out : null;


	protected override void Evaluate()
	{
		Set( "Out", (double)number );
		Set( "Text", message );
	}
}

/// <summary>One PIN wire and the part it feeds. (The script host loads no tuples.)</summary>
public sealed class CircuitPinFeed
{
	public CircuitComponent Target { get; set; }
	public CircuitWire Wire { get; set; }
}

/// <summary>Which port values are only ever shown as dots. Every readout asks here.</summary>
public static class CircuitSecrets
{
	public const string Dots = "••••";

	public static bool Hidden( CircuitComponent part, CircuitPort port )
	{
		if ( port is null ) return false;
		if ( !port.IsInput ) return part is CircuitConstant constant && constant.Secret;
		if ( IsPin( part, port.Id ) ) return true;

		// Anything a secret Constant is wired straight into. Wires are the host's, which makes every readout.
		foreach ( var wire in part.Wires )
			if ( wire?.Source is CircuitConstant { Secret: true } && string.Equals( wire.Input, port.Id, StringComparison.OrdinalIgnoreCase ) ) return true;
		return false;
	}

	/// <summary>Whether <paramref name="input"/> of <paramref name="part"/> is a keypad's PIN.</summary>
	public static bool IsPin( CircuitComponent part, string input ) =>
		(part is CircuitKeypad || part is CircuitDoorDevice) && string.Equals( input, "PIN", StringComparison.OrdinalIgnoreCase );

	/// <summary>The value as a player may read it.</summary>
	public static string Shown( CircuitComponent part, CircuitPort port ) =>
		Hidden( part, port ) ? Dots : port?.Value?.ToString();
}
