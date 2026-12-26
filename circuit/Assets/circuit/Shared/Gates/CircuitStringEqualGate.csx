/// <summary>
/// String: Out is on when A and B are the same text (case matters). Out is also a Sandbox signal output.
/// </summary>
[Title( "#circuit.gate.string_equal" ), Icon( "drag_handle" )]
public sealed class CircuitStringEqualGate : CircuitComponent
{
	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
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
		ports.Input( "A", CircuitType.String );
		ports.Input( "B", CircuitType.String );
		ports.Output( "Out", CircuitType.Bool, native: true );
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
		Set( "Out", string.Equals( Text( "A" ), Text( "B" ), StringComparison.Ordinal ) );
	}
}
