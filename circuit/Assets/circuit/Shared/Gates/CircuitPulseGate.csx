/// <summary>
/// Time: while Run is on, Out turns on for one tick every Interval seconds, starting one Interval
/// after Run turns on. All ports are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.pulse" ), Icon( "monitor_heart" )]
public sealed class CircuitPulseGate : CircuitComponent
{
	/// <summary>
	/// The shortest interval allowed, one fixed tick at 50 ticks a second.
	/// </summary>
	public const float MinInterval = 0.02f;

	float interval = 1;
	double waited;

	/// <summary>
	/// Seconds between pulses (0.02…3600).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.interval" ), Range( 0.02f, 3600 )]
	public float Interval
	{
		get => interval;
		set => interval = float.IsFinite( value ) ? Math.Clamp( value, MinInterval, 3600 ) : 1;
	}

	/// <summary>
	/// Pulses while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Run { get => Bool( "Run" ); set => Receive( "Run", value ); }

	/// <summary>
	/// The pulse, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Run", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Think( float delta )
	{
		if ( !Bool( "Run" ) )
		{
			waited = 0;
			Set( "Out", false );
			return;
		}

		waited += delta;
		var pulse = waited >= Interval - 0.0001;
		if ( pulse ) waited = Math.Max( 0, waited - Interval );

		Set( "Out", pulse );
	}
}
