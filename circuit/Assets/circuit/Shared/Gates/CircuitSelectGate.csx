/// <summary>
/// Selection: Out = input at Index (1 picks A, 2 B, 3 C, 4 D; Index is rounded). Any other
/// Index returns the bound type’s default. Native data pins carry numeric signals only.
/// </summary>
[Title( "#circuit.gate.select" ), Icon( "alt_route" )]
public sealed class CircuitSelectGate : CircuitSelector
{
	static readonly string[] choices = { "A", "B", "C", "D" };

	/// <summary>
	/// Which input to pass on (1…4), as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Index { get => (float)Number( "Index" ); set => Receive( "Index", value ); }

	/// <summary>
	/// Choice 1, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float A { get => (float)Number( "A" ); set => ReceiveData( "A", value ); }

	/// <summary>
	/// Choice 2, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float B { get => (float)Number( "B" ); set => ReceiveData( "B", value ); }

	/// <summary>
	/// Choice 3, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float C { get => (float)Number( "C" ); set => ReceiveData( "C", value ); }

	/// <summary>
	/// Choice 4, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float D { get => (float)Number( "D" ); set => ReceiveData( "D", value ); }

	/// <summary>
	/// The picked value, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Index", CircuitType.Number );
		foreach ( var choice in choices ) ports.Input( choice, CircuitType.Number );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		var index = (int)Math.Round( Number( "Index" ), MidpointRounding.AwayFromZero );
		Set( "Out", index >= 1 && index <= choices.Length ? Input( choices[index - 1] ) : CircuitValue.Default( Ports.FindOutput( "Out" ).Type ) );
	}
}
