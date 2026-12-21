/// <summary>
/// Memory: when Store turns on, Out takes Data and keeps it until the next time. Reset puts Out
/// back to 0. All ports are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.latch" ), Icon( "save" )]
public sealed class CircuitLatchGate : CircuitComponent
{
	bool wasStoring;
	int initialInputs;

	/// <summary>
	/// Record only which sources were active when copied. A deliberately disabled
	/// root and a root still waiting to spawn otherwise look identical on load.
	/// </summary>
	[Property, Hide]
	public int ActiveInputs
	{
		get => ActiveInput( "Store", 1 ) | ActiveInput( "Data", 2 ) | ActiveInput( "Reset", 4 );
		set => initialInputs = value >= 0 && value <= 7 ? value : 0;
	}

	int ActiveInput( string input, int bit )
	{
		var wire = WireInto( input );
		return wire is not null && wire.IsLive && wire.Source.Active ? bit : 0;
	}

	/// <summary>
	/// A restored edge is eligible once, never on subsequent re-enables.
	/// </summary>
	public int TakeInitialInputs()
	{
		var inputs = initialInputs;
		initialInputs = 0;
		return inputs;
	}

	/// <summary>
	/// Consume a cancelled initial edge without sampling a replacement wire.
	/// </summary>
	public void DiscardInitialEdge() => wasStoring = Store;

	/// <summary>
	/// The value to remember, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Data { get => (float)Number( "Data" ); set => Receive( "Data", value ); }

	/// <summary>
	/// Remembers Data when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Store { get => Bool( "Store" ); set => Receive( "Store", value ); }

	/// <summary>
	/// Clears the memory to 0 while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Reset { get => Bool( "Reset" ); set => Receive( "Reset", value ); }

	/// <summary>
	/// The remembered value, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Data", CircuitType.Number );
		ports.Input( "Store", CircuitType.Bool );
		ports.Input( "Reset", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		var storing = Bool( "Store" );
		var rising = storing && !wasStoring;
		wasStoring = storing;

		if ( Bool( "Reset" ) ) Set( "Out", 0.0 );
		else if ( rising ) Set( "Out", Number( "Data" ) );
	}
}
