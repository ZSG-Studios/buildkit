/// <summary>
/// A gate that combines two on/off inputs: A, B → Out. Each gate overrides <see cref="Combine"/>.
/// A, B and Out are also Sandbox signal ports.
/// </summary>
[Hide]
public class CircuitBinaryLogicGate : CircuitMultiGate
{
	/// <summary>
	/// Input A, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool A { get => Bool( "A" ); set => Signal( 0, CircuitValue.Of( value ) ); }

	/// <summary>
	/// Input B, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool B { get => Bool( "B" ); set => Signal( 1, CircuitValue.Of( value ) ); }

	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "A", CircuitType.Bool );
		ports.Input( "B", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected virtual bool Inverted => false;

	protected override void Evaluate()
	{
		var result = Combine( Bool( "A" ), Bool( "B" ) );
		if ( Slots > 3 )
		{
			var invert = Inverted;
			for ( int i = 2; i < 8; i++ )
				if ( (Slots & (1 << i)) != 0 ) result = Combine( invert ? !result : result, Bool( Names[i] ) );
		}
		Set( "Out", result );
	}

	/// <summary>
	/// The result for <paramref name="a"/> and <paramref name="b"/>.
	/// </summary>
	protected virtual bool Combine( bool a, bool b ) => false;
}

/// <summary>Only the four expandable logic gates expose extra native pins.</summary>
[Hide]
public class CircuitExpandableLogicGate : CircuitBinaryLogicGate
{
	public override bool Expandable => true;
	[SignalInput] public bool C { get => Bool( "C" ); set => Signal( 2, CircuitValue.Of( value ) ); }
	[SignalInput] public bool D { get => Bool( "D" ); set => Signal( 3, CircuitValue.Of( value ) ); }
	[SignalInput] public bool E { get => Bool( "E" ); set => Signal( 4, CircuitValue.Of( value ) ); }
	[SignalInput] public bool F { get => Bool( "F" ); set => Signal( 5, CircuitValue.Of( value ) ); }
	[SignalInput] public bool G { get => Bool( "G" ); set => Signal( 6, CircuitValue.Of( value ) ); }
	[SignalInput] public bool H { get => Bool( "H" ); set => Signal( 7, CircuitValue.Of( value ) ); }
}
