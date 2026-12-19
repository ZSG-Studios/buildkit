/// <summary>
/// Memory: each time In turns on, Out flips between off and on. Reset turns Out off.
/// All ports are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.toggle" ), Icon( "toggle_on" )]
public sealed class CircuitToggleGate : CircuitComponent
{
	bool wasOn;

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

	/// <summary>
	/// The toggled state, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "In", CircuitType.Bool );
		ports.Input( "Reset", CircuitType.Bool );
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
		else if ( rising ) Set( "Out", !Output( "Out" ).IsOn );
	}
}
