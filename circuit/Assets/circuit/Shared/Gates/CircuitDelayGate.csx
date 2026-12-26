/// <summary>
/// Time: Out follows In in arrival order. Queued changes keep their original deadlines when Seconds changes.
/// Zero delay passes immediately when the queue is empty. In and Out are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.delay" ), Icon( "hourglass_bottom" )]
public sealed class CircuitDelayGate : CircuitComponent
{
	/// <summary>
	/// The most changes waiting at once. Older ones are dropped first.
	/// </summary>
	public const int MaxPending = 1024;

	readonly Queue<double> dueTimes = new();
	readonly Queue<CircuitValue> values = new();
	float seconds = 1;
	double clock;
	CircuitValue latest = CircuitValue.Of( 0.0 );

	/// <summary>
	/// How long each change waits (0…60 seconds).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.seconds" ), Range( 0, 60 )]
	public float Seconds
	{
		get => seconds;
		set { if ( MayEditSettings( Rpc.Caller ) ) seconds = float.IsFinite( value ) ? Math.Clamp( value, 0, 60 ) : 1; }
	}

	/// <summary>
	/// The value to pass on later, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float In { get => (float)Number( "In" ); set => Receive( "In", value ); }

	/// <summary>
	/// The delayed value, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	/// <summary>
	/// How many changes are waiting.
	/// </summary>
	public int Pending => values.Count;

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Any( "In", true );
		ports.Any( "Out", false, native: true );
		ports.Setting( "Seconds", CircuitType.Number );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		// Only real changes wait in line, so evaluating again with the same input adds nothing.
		var value = Input( "In" );
		if ( value.Same( latest ) ) return;

		latest = value;
		var seconds = Math.Clamp( SettingNumber( "Seconds", Seconds ), 0, 60 );
		if ( seconds <= 0 && values.Count == 0 )
		{
			Set( "Out", value );
			return;
		}

		if ( values.Count >= MaxPending )
		{
			dueTimes.Dequeue();
			values.Dequeue();
		}

		dueTimes.Enqueue( clock + seconds );
		values.Enqueue( value );
	}

	protected override void Think( float delta )
	{
		clock += delta;
		while ( values.Count > 0 && dueTimes.Peek() <= clock + 0.0001 )
		{
			dueTimes.Dequeue();
			Set( "Out", values.Dequeue() );
		}
	}
}
