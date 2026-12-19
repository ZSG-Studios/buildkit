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
	public float X { get => (float)Number( "X" ); set => Receive( "X", value ); }

	/// <summary>
	/// The Y part, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Y { get => (float)Number( "Y" ); set => Receive( "Y", value ); }

	/// <summary>
	/// The Z part, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Z { get => (float)Number( "Z" ); set => Receive( "Z", value ); }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "X", CircuitType.Number );
		ports.Input( "Y", CircuitType.Number );
		ports.Input( "Z", CircuitType.Number );
		ports.Output( "Out", CircuitType.Vector );
	}

	protected override void Evaluate() => Set( "Out", new Vector3( (float)Number( "X" ), (float)Number( "Y" ), (float)Number( "Z" ) ) );
}
