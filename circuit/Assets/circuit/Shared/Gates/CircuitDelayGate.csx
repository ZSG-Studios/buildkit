/// <summary>
/// Time: Out follows In, Seconds later. Every change of In arrives in order. With Seconds at 0,
/// Out follows In at once. In and Out are also Sandbox signal ports.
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
		ports.Output( "Out", CircuitType.Number, () => Out );
	}

	protected override void Evaluate()
	{
		if ( Seconds <= 0 && values.Count == 0 )
		{
			Set( "Out", Number( "In" ) );
			return;
		}

		if ( values.Count >= MaxPending )
		{
			dueTimes.Dequeue();
			values.Dequeue();
		}

		dueTimes.Enqueue( clock + Seconds );
		values.Enqueue( Number( "In" ) );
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
