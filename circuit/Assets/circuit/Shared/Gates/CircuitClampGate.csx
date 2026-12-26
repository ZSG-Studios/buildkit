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
	public float Value
	{
		get => (float)Number( "Value" );
		set
		{
			var first = typedValue.Fed();
			Receive( "Value", value );
			if ( first ) Refresh();
		}
	}

	readonly CircuitTypedInput typedValue = new();

	/// <summary>Value while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.value" )]
	public string ValueValue { get => typedValue.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedValue.Type( this, "Value", value ) ) Refresh(); } }

	/// <summary>
	/// The lowest Out may be, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Min
	{
		get => (float)Number( "Min" );
		set
		{
			var first = typedMin.Fed();
			Receive( "Min", value );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// The highest Out may be, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Max
	{
		get => (float)Number( "Max" );
		set
		{
			var first = typedMax.Fed();
			Receive( "Max", value );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	readonly CircuitTypedInput typedMin = new();

	/// <summary>Min while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.minimum" )]
	public string MinValue { get => typedMin.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedMin.Type( this, "Min", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedMax = new();

	/// <summary>Max while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.maximum" )]
	public string MaxValue { get => typedMax.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedMax.Type( this, "Max", value ) ) Refresh(); } }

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
		typedValue.Apply( this, "Value" );
		typedMin.Apply( this, "Min" );
		typedMax.Apply( this, "Max" );
		var min = Number( "Min" );
		var max = Number( "Max" );
		Set( "Out", min > max ? min : Math.Clamp( Number( "Value" ), min, max ) );
	}
}
