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
	readonly Queue<double> values = new();
	float seconds = 1;
	double clock;
	double latest;

	/// <summary>
	/// How long each change waits (0…60 seconds).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.seconds" ), Range( 0, 60 )]
	public float Seconds
	{
		get => seconds;
		set => seconds = float.IsFinite( value ) ? Math.Clamp( value, 0, 60 ) : 1;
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
		ports.Input( "In", CircuitType.Number );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		// Only real changes wait in line, so evaluating again with the same input adds nothing.
		var value = Number( "In" );
		if ( value == latest ) return;

		latest = value;
		if ( Seconds <= 0 && values.Count == 0 )
		{
			Set( "Out", value );
			return;
		}

		if ( values.Count >= MaxPending )
		{
			dueTimes.Dequeue();
			values.Dequeue();
		}

		dueTimes.Enqueue( clock + Seconds );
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
