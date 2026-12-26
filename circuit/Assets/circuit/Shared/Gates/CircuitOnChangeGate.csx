/// <summary>
/// Time: Changed turns on for a moment whenever In becomes a different value of any kind, and Previous gives the value
/// from before. Wiring something in is not a change. A change during a pulse starts a new pulse one tick later.
/// </summary>
[Title( "#circuit.gate.on_change" ), Icon( "notification_important" )]
public sealed class CircuitOnChangeGate : CircuitComponent
{
	float seconds = 0.1f;
	CircuitValue latest;
	CircuitWire known;
	double left;
	bool fresh;
	bool again;

	/// <summary>
	/// How long Changed stays on (0…60 seconds). It always lasts at least one tick.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.seconds" ), Range( 0, 60 )]
	public float Seconds
	{
		get => seconds;
		set { if ( MayEditSettings( Rpc.Caller ) ) seconds = Clean( value, 0, 60, 0.1f ); }
	}

	/// <summary>
	/// The number to watch, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float In { get => (float)Number( "In" ); set => Receive( "In", value ); }

	/// <summary>
	/// The pulse, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Changed { get; set; } = new();

	/// <summary>
	/// The value from before as a number, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Previous { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Any( "In", true );
		ports.Setting( "Seconds", CircuitType.Number );
		ports.Output( "Changed", CircuitType.Bool, native: true );
		ports.Any( "Previous", false, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Changed" ) return Changed;
		if ( id == "Previous" ) return Previous;
		return null;
	}

	// A wire that is new, or whose source has only now been loaded, brings the value to compare with.
	bool Rewired()
	{
		var wire = WireInto( "In" );
		if ( wire is not null && !wire.IsLive ) wire = null;
		if ( wire == known ) return false;
		known = wire;
		return true;
	}

	protected override void Evaluate()
	{
		var value = Input( "In" );
		if ( Rewired() || latest is null )
		{
			latest = value;
			return;
		}
		if ( value.Same( latest ) ) return;

		Set( "Previous", latest );
		latest = value;
		if ( Output( "Changed" ).IsOn ) again = true;
		else Pulse();
	}

	void Pulse()
	{
		again = false;
		fresh = true;
		left = Math.Clamp( SettingNumber( "Seconds", (double)Seconds ), 0, 60 );
		Set( "Changed", true );
	}

	protected override void Think( float delta )
	{
		if ( Rewired() ) latest = Input( "In" );

		if ( !Output( "Changed" ).IsOn )
		{
			if ( again ) Pulse();
			return;
		}

		// The tick it began in doesn't count, so everybody sees even the shortest pulse.
		if ( fresh )
		{
			fresh = false;
			return;
		}
		left -= delta;
		if ( again || left <= 0.0001 ) Set( "Changed", false );
	}
}
