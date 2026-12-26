/// <summary>
/// Memory: each time In turns on, Out flips between off and on. Set turns Out on and Reset turns it
/// off; Reset wins.
/// All ports are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.toggle" ), Icon( "toggle_on" )]
public sealed class CircuitToggleGate : CircuitComponent
{
	bool wasOn;
	int initialInputs;

	/// <summary>
	/// Active sources at copy time. Bit 1 is In and bit 4 is Reset.
	/// </summary>
	[Property, Hide]
	public int ActiveInputs
	{
		get => ActiveInput( "In", 1 ) | ActiveInput( "Reset", 4 );
		set => initialInputs = value >= 0 && value <= 7 ? value & 5 : 0;
	}

	int ActiveInput( string input, int bit )
	{
		return CircuitWire.HasActiveSource( Wires, input ) ? bit : 0;
	}

	/// <summary>
	/// Consume the copy hint once, never on re-enable.
	/// </summary>
	public int TakeInitialInputs()
	{
		var inputs = initialInputs;
		initialInputs = 0;
		return inputs;
	}

	/// <summary>
	/// A cancelled sample cannot turn a held input into a new press.
	/// </summary>
	public void DiscardInitialEdge() => wasOn = In;

	/// <summary>
	/// Flips Out when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool In { get => Bool( "In" ); set => Receive( "In", value ); }

	/// <summary>
	/// Turns Out off while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Reset { get => Bool( "Reset" ); set => Receive( "Reset", value ); }

	/// <summary>Turns Out on while on, as a stock Sandbox signal input. The port is Set.</summary>
	[SignalInput]
	public bool SetOn { get => Bool( "Set" ); set => Receive( "Set", value ); }

	/// <summary>
	/// The toggled state, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "In", CircuitType.Bool );
		ports.Input( "Reset", CircuitType.Bool );
		ports.Input( "Set", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		var on = Bool( "In" );
		var rising = on && !wasOn;
		wasOn = on;

		if ( Bool( "Reset" ) ) Set( "Out", false );
		else if ( Bool( "Set" ) ) Set( "Out", true );
		else if ( rising ) Set( "Out", !Output( "Out" ).IsOn );
	}
}
