/// <summary>
/// Vector: Out = the vector (X, Y, Z). X, Y and Z are also Sandbox signal inputs.
/// </summary>
[Title( "#circuit.gate.vector_compose" ), Icon( "open_with" )]
public sealed class CircuitVectorComposeGate : CircuitComponent
{
	/// <summary>
	/// The X part, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float X
	{
		get => (float)Number( "X" );
		set
		{
			var first = typedX.Fed();
			Receive( "X", value );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// The Y part, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Y
	{
		get => (float)Number( "Y" );
		set
		{
			var first = typedY.Fed();
			Receive( "Y", value );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// The Z part, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Z
	{
		get => (float)Number( "Z" );
		set
		{
			var first = typedZ.Fed();
			Receive( "Z", value );
			if ( first ) Refresh();
		}
	}

	readonly CircuitTypedInput typedX = new();

	/// <summary>X while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.x" )]
	public string XValue { get => typedX.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedX.Type( this, "X", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedY = new();

	/// <summary>Y while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.y" )]
	public string YValue { get => typedY.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedY.Type( this, "Y", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedZ = new();

	/// <summary>Z while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.z" )]
	public string ZValue { get => typedZ.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedZ.Type( this, "Z", value ) ) Refresh(); } }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "X", CircuitType.Number );
		ports.Input( "Y", CircuitType.Number );
		ports.Input( "Z", CircuitType.Number );
		ports.Output( "Out", CircuitType.Vector );
	}

	protected override void Evaluate()
	{
		typedX.Apply( this, "X" );
		typedY.Apply( this, "Y" );
		typedZ.Apply( this, "Z" );
		Set( "Out", new Vector3( (float)Number( "X" ), (float)Number( "Y" ), (float)Number( "Z" ) ) );
	}
}
