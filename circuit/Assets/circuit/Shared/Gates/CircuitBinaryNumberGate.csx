/// <summary>
/// A gate that combines two numbers: A, B → Out. Each gate overrides <see cref="Compute"/>.
/// A, B and Out are also Sandbox signal ports.
/// </summary>
[Hide]
public class CircuitBinaryNumberGate : CircuitMultiGate
{
	/// <summary>
	/// Input A, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float A
	{
		get => (float)Number( "A" );
		set
		{
			var first = typedA.Fed();
			Signal( 0, CircuitValue.Of( (double)value ) );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// Input B, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float B
	{
		get => (float)Number( "B" );
		set
		{
			var first = typedB.Fed();
			Signal( 1, CircuitValue.Of( (double)value ) );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	readonly CircuitTypedInput typedA = new();

	/// <summary>A while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.a" )]
	public string AValue { get => typedA.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedA.Type( this, "A", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedB = new();

	/// <summary>B while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.b" )]
	public string BValue { get => typedB.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedB.Type( this, "B", value ) ) Refresh(); } }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Number );
		ports.Input( "B", CircuitType.Number );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		typedA.Apply( this, "A" );
		typedB.Apply( this, "B" );
		var result = Compute( Number( "A" ), Number( "B" ) );
		if ( Slots > 3 )
			for ( int i = 2; i < 8; i++ )
				if ( (Slots & (1 << i)) != 0 ) result = Compute( result, Number( Names[i] ) );
		Set( "Out", result );
	}

	/// <summary>
	/// The result for <paramref name="a"/> and <paramref name="b"/>.
	/// </summary>
	protected virtual double Compute( double a, double b ) => a;
}

/// <summary>Only the four expandable number gates expose extra native pins.</summary>
[Hide]
public class CircuitExpandableNumberGate : CircuitBinaryNumberGate
{
	public override bool Expandable => true;
	[SignalInput] public float C { get => (float)Number( "C" ); set => Signal( 2, CircuitValue.Of( (double)value ) ); }
	[SignalInput] public float D { get => (float)Number( "D" ); set => Signal( 3, CircuitValue.Of( (double)value ) ); }
	[SignalInput] public float E { get => (float)Number( "E" ); set => Signal( 4, CircuitValue.Of( (double)value ) ); }
	[SignalInput] public float F { get => (float)Number( "F" ); set => Signal( 5, CircuitValue.Of( (double)value ) ); }
	[SignalInput] public float G { get => (float)Number( "G" ); set => Signal( 6, CircuitValue.Of( (double)value ) ); }
	[SignalInput] public float H { get => (float)Number( "H" ); set => Signal( 7, CircuitValue.Of( (double)value ) ); }
}
