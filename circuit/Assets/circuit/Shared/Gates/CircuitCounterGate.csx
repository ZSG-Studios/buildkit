/// <summary>
/// Memory: counts up by Step each time Increment turns on and down each time Decrement turns on.
/// Reset puts the count back to 0. The count stays between Minimum and Maximum when those are set.
/// Step, Minimum and Maximum can be wired.
/// </summary>
[Title( "#circuit.gate.counter" ), Icon( "pin" )]
public sealed class CircuitCounterGate : CircuitComponent
{
	bool wasUp;
	bool wasDown;
	float step = 1;
	float minimum = -NoLimit;
	float maximum = NoLimit;
	int initialInputs;

	/// <summary>A Minimum this low, or a Maximum this high, is no limit.</summary>
	public const float NoLimit = 1000000000;

	/// <summary>
	/// Active sources at copy time. Bits 1, 2 and 4 are Increment, Decrement and Reset.
	/// </summary>
	[Property, Hide]
	public int ActiveInputs
	{
		get => ActiveInput( "Increment", 1 ) | ActiveInput( "Decrement", 2 ) | ActiveInput( "Reset", 4 );
		set => initialInputs = value >= 0 && value <= 7 ? value : 0;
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
	/// Consume only the interrupted directions, leaving live input history alone.
	/// </summary>
	public void DiscardInitialEdge( int inputs )
	{
		if ( (inputs & 1) != 0 ) wasUp = Increment;
		if ( (inputs & 2) != 0 ) wasDown = Decrement;
	}

	/// <summary>
	/// How much each count adds or takes away (-1000…1000).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.step" ), Range( -1000, 1000 )]
	public float Step
	{
		get => step;
		set { if ( MayEditSettings( Rpc.Caller ) ) step = float.IsFinite( value ) ? Math.Clamp( value, -1000, 1000 ) : 1; }
	}

	/// <summary>The lowest the count goes.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.minimum" ), Range( -1000000000, 1000000000 )]
	public float Minimum
	{
		get => minimum;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			minimum = float.IsFinite( value ) ? Math.Clamp( value, -NoLimit, NoLimit ) : -NoLimit;
			Refresh();
		}
	}

	/// <summary>The highest the count goes. Wins over a Minimum above it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.maximum" ), Range( -1000000000, 1000000000 )]
	public float Maximum
	{
		get => maximum;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			maximum = float.IsFinite( value ) ? Math.Clamp( value, -NoLimit, NoLimit ) : NoLimit;
			Refresh();
		}
	}

	/// <summary>
	/// Counts up when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Increment { get => Bool( "Increment" ); set => Receive( "Increment", value ); }

	/// <summary>
	/// Counts down when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Decrement { get => Bool( "Decrement" ); set => Receive( "Decrement", value ); }

	/// <summary>
	/// Holds the count at 0 while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Reset { get => Bool( "Reset" ); set => Receive( "Reset", value ); }

	/// <summary>
	/// The count, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Count { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Increment", CircuitType.Bool );
		ports.Input( "Decrement", CircuitType.Bool );
		ports.Input( "Reset", CircuitType.Bool );
		ports.Setting( "Step", CircuitType.Number );
		ports.Setting( "Minimum", CircuitType.Number );
		ports.Setting( "Maximum", CircuitType.Number );
		ports.Output( "Count", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Count" ) return Count;
		return null;
	}

	protected override void Evaluate() => CountEdges( Increment, Decrement );

	/// <summary>
	/// The opposite direction may be a live or native input while a copied edge waits.
	/// </summary>
	public void EvaluateLiveInputs( int pending )
	{
		CountEdges( (pending & 1) == 0 && Increment, (pending & 2) == 0 && Decrement );
	}

	void CountEdges( bool up, bool down )
	{
		var count = Output( "Count" ).Number;

		var amount = Math.Clamp( SettingNumber( "Step", step ), -1000, 1000 );
		if ( up && !wasUp ) count += amount;
		if ( down && !wasDown ) count -= amount;
		wasUp = up;
		wasDown = down;

		if ( Bool( "Reset" ) ) count = 0;
		var low = SettingNumber( "Minimum", minimum );
		var high = SettingNumber( "Maximum", maximum );
		if ( low > -NoLimit && count < low ) count = low;
		if ( high < NoLimit && count > high ) count = high;
		Set( "Count", count );
	}
}
