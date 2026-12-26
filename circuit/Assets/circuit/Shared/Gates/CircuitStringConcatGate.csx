/// <summary>
/// String: Out = A followed by B.
/// </summary>
[Title( "#circuit.gate.string_concat" ), Icon( "join_right" )]
public sealed class CircuitStringConcatGate : CircuitComponent
{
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
		ports.Output( "Out", CircuitType.String );
	}

	protected override void Evaluate()
	{
		typedA.Apply( this, "A" );
		typedB.Apply( this, "B" );
		Set( "Out", Text( "A" ) + Text( "B" ) );
	}
}
