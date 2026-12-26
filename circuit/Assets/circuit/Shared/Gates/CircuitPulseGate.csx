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
		set { if ( MayEditSettings( Rpc.Caller ) ) interval = float.IsFinite( value ) ? Math.Clamp( value, MinInterval, 3600 ) : 1; }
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
		ports.Setting( "Interval", CircuitType.Number );
		ports.Output( "Out", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	public double EffectiveHz { get; private set; }

	// Keep long intervals visible, without exposing float tick noise such as 25.000001 Hz.
	public string Frequency => EffectiveHz.ToString( EffectiveHz < 1 ? "0.######" : "0.####",
		System.Globalization.CultureInfo.InvariantCulture ) + " Hz";

	public override string Describe() => Frequency + " | " + base.Describe();

	public static string ReadFrequency( string readout )
	{
		if ( string.IsNullOrEmpty( readout ) ) return null;
		var end = readout.IndexOf( " Hz | ", StringComparison.Ordinal );
		if ( end < 1 || end + 6 >= readout.Length ) return null;
		if ( !double.TryParse( readout.Substring( 0, end ), System.Globalization.NumberStyles.AllowDecimalPoint,
			System.Globalization.CultureInfo.InvariantCulture, out var hz ) || !double.IsFinite( hz ) || hz < 0 ) return null;
		return readout.Substring( 0, end + 3 );
	}

	protected override void Think( float delta )
	{
		if ( !Bool( "Run" ) )
		{
			waited = 0;
			EffectiveHz = 0;
			Set( "Out", false );
			return;
		}

		if ( !float.IsFinite( delta ) || delta <= 0 ) return;
		var period = Math.Max( Math.Clamp( SettingNumber( "Interval", interval ), MinInterval, 3600 ), 2.0 * delta );
		EffectiveHz = 1.0 / period;
		waited += delta;
		var pulse = !Output( "Out" ).IsOn && waited >= period - 0.0001;
		// An edge admitted just before the boundary still owes that fraction on the next cycle.
		if ( pulse ) waited = (waited - period) % period;

		Set( "Out", pulse );
	}
}
