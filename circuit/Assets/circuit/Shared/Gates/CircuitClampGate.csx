/// <summary>
/// Out = Value kept between Min and Max. When Min is above Max, Out is Min.
/// All ports are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.clamp" ), Icon( "compress" )]
public sealed class CircuitClampGate : CircuitComponent
{
	/// <summary>
	/// The value to clamp, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Value { get => (float)Number( "Value" ); set => Receive( "Value", value ); }

	/// <summary>
	/// The lowest Out may be, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Min { get => (float)Number( "Min" ); set => Receive( "Min", value ); }

	/// <summary>
	/// The highest Out may be, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Max { get => (float)Number( "Max" ); set => Receive( "Max", value ); }

	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Value", CircuitType.Number );
		ports.Input( "Min", CircuitType.Number );
		ports.Input( "Max", CircuitType.Number );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		var min = Number( "Min" );
		var max = Number( "Max" );
		Set( "Out", min > max ? min : Math.Clamp( Number( "Value" ), min, max ) );
	}
}
