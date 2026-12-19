/// <summary>
/// Time: Elapsed counts seconds while Run is on and holds while it's off. Reset puts it back to 0.
/// All ports are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.timer" ), Icon( "timer" )]
public sealed class CircuitTimerGate : CircuitComponent
{
	double elapsed;

	/// <summary>
	/// Counts while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Run { get => Bool( "Run" ); set => Receive( "Run", value ); }

	/// <summary>
	/// Holds the time at 0 while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Reset { get => Bool( "Reset" ); set => Receive( "Reset", value ); }

	/// <summary>
	/// Seconds counted, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Elapsed { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Run", CircuitType.Bool );
		ports.Input( "Reset", CircuitType.Bool );
		ports.Output( "Elapsed", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Elapsed" ) return Elapsed;
		return null;
	}

	protected override void Evaluate()
	{
		if ( !Bool( "Reset" ) ) return;

		elapsed = 0;
		Set( "Elapsed", elapsed );
	}

	protected override void Think( float delta )
	{
		if ( Bool( "Reset" ) ) elapsed = 0;
		else if ( Bool( "Run" ) ) elapsed += delta;

		Set( "Elapsed", elapsed );
	}
}
