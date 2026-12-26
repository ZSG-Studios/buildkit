/// <summary>
/// Vector: Out = Vector × Scale. Scale is also a Sandbox signal input.
/// </summary>
[Title( "#circuit.gate.vector_scale" ), Icon( "zoom_out_map" )]
public sealed class CircuitVectorScaleGate : CircuitComponent
{
	/// <summary>
	/// The multiplier, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Scale
	{
		get => (float)Number( "Scale" );
		set
		{
			var first = typedScale.Fed();
			Receive( "Scale", value );
			if ( first ) Refresh();
		}
	}

	readonly CircuitTypedInput typedScale = new();

	/// <summary>Scale while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.scale" )]
	public string ScaleValue { get => typedScale.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedScale.Type( this, "Scale", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedVector = new();

	/// <summary>Vector, as "x, y, z", while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.vector" )]
	public string VectorValue { get => typedVector.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedVector.Type( this, "Vector", value ) ) Refresh(); } }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Vector", CircuitType.Vector );
		ports.Input( "Scale", CircuitType.Number );
		ports.Output( "Out", CircuitType.Vector );
	}

	protected override void Evaluate()
	{
		typedVector.Apply( this, "Vector" );
		typedScale.Apply( this, "Scale" );
		Set( "Out", Vector( "Vector" ) * (float)Number( "Scale" ) );
	}
}
