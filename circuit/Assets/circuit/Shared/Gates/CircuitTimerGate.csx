/// <summary>
/// Time: Elapsed counts seconds while Run is on and holds while it's off. Reset puts it back to 0.
/// Done turns on once Elapsed reaches Target (0 is no target), and Target can be wired.
/// All ports but Target are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.timer" ), Icon( "timer" )]
public sealed class CircuitTimerGate : CircuitComponent
{
	double elapsed;
	float target;

	/// <summary>The seconds at which Done turns on. 0 for none.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.target" ), Range( 0, 1000000 )]
	public float Target
	{
		get => target;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			target = float.IsFinite( value ) ? Math.Clamp( value, 0, 1000000 ) : 0;
			Refresh();
		}
	}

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

	/// <summary>On once the target is reached, as a stock Sandbox signal output.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Done { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Run", CircuitType.Bool );
		ports.Input( "Reset", CircuitType.Bool );
		ports.Setting( "Target", CircuitType.Number );
		ports.Output( "Elapsed", CircuitType.Number, native: true );
		ports.Output( "Done", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Elapsed" ) return Elapsed;
		if ( id == "Done" ) return Done;
		return null;
	}

	protected override void Evaluate()
	{
		if ( Bool( "Reset" ) ) elapsed = 0;
		Report();
	}

	void Report()
	{
		Set( "Elapsed", elapsed );
		var goal = SettingNumber( "Target", target );
		Set( "Done", goal > 0 && elapsed >= goal - 0.0001 );
	}

	protected override void Think( float delta )
	{
		if ( Bool( "Reset" ) ) elapsed = 0;
		else if ( Bool( "Run" ) ) elapsed += delta;

		Report();
	}
}
