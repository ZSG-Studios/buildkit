/// <summary>
/// Out takes a new random number between Min and Max each time Trigger turns on, and keeps it until the next.
/// Whole gives whole numbers only, both ends included. Trigger and Out are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.random" ), Icon( "casino" )]
public sealed class CircuitRandomGate : CircuitComponent
{
	/// <summary>The farthest from 0 that Min and Max may be.</summary>
	public const float Most = 1000000;

	float min;
	float max = 100;
	bool whole = true;
	bool wasOn;
	bool rolled;

	/// <summary>
	/// The lowest number that can come out.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.minimum" )]
	public float Min
	{
		get => min;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; min = Clean( value, -Most, Most, 0 ); Refresh(); }
	}

	/// <summary>
	/// The highest number that can come out.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.maximum" )]
	public float Max
	{
		get => max;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; max = Clean( value, -Most, Most, 100 ); Refresh(); }
	}

	/// <summary>
	/// Whole numbers only.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.whole" )]
	public bool Whole
	{
		get => whole;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; whole = value; Refresh(); }
	}

	/// <summary>
	/// Gives a new number when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Trigger { get => Bool( "Trigger" ); set => Receive( "Trigger", value ); }

	/// <summary>
	/// The number, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Trigger", CircuitType.Bool );
		ports.Setting( "Min", CircuitType.Number );
		ports.Setting( "Max", CircuitType.Number );
		ports.Setting( "Whole", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		var on = Bool( "Trigger" );
		var rising = on && !wasOn;
		wasOn = on;

		var low = Math.Clamp( SettingNumber( "Min", (double)Min ), -Most, Most );
		var high = Math.Clamp( SettingNumber( "Max", (double)Max ), -Most, Most );
		if ( low > high )
		{
			var swap = low;
			low = high;
			high = swap;
		}

		// A number the range no longer allows is replaced at once; any other waits for Trigger.
		var now = Output( "Out" ).Number;
		var wholes = SettingBool( "Whole", Whole );
		if ( rolled && !rising && now >= low && now <= high && (!wholes || now == Math.Floor( now ) || Math.Ceiling( low ) > high) ) return;

		rolled = true;
		var first = Math.Ceiling( low );
		var last = Math.Floor( high );
		if ( wholes && first <= last )
			Set( "Out", Math.Min( last, first + Math.Floor( Game.Random.NextDouble() * (last - first + 1) ) ) );
		else Set( "Out", low + Game.Random.NextDouble() * (high - low) );
	}
}
