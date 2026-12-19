/// <summary>
/// Memory: counts up by Step each time Increment turns on and down each time Decrement turns on.
/// Reset puts the count back to 0. All ports are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.counter" ), Icon( "pin" )]
public sealed class CircuitCounterGate : CircuitComponent
{
	bool wasUp;
	bool wasDown;
	float step = 1;

	/// <summary>
	/// How much each count adds or takes away (-1000…1000).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.step" ), Range( -1000, 1000 )]
	public float Step
	{
		get => step;
		set => step = float.IsFinite( value ) ? Math.Clamp( value, -1000, 1000 ) : 1;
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
		ports.Output( "Count", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Count" ) return Count;
		return null;
	}

	protected override void Evaluate()
	{
		var up = Bool( "Increment" );
		var down = Bool( "Decrement" );
		var count = Output( "Count" ).Number;

		if ( up && !wasUp ) count += Step;
		if ( down && !wasDown ) count -= Step;
		wasUp = up;
		wasDown = down;

		Set( "Count", Bool( "Reset" ) ? 0.0 : count );
	}
}
