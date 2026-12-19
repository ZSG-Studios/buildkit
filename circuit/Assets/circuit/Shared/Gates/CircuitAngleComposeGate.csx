/// <summary>
/// Vector: Out = the angle (Pitch, Yaw, Roll) in degrees. All three are also Sandbox signal inputs.
/// </summary>
[Title( "#circuit.gate.angle_compose" ), Icon( "3d_rotation" )]
public sealed class CircuitAngleComposeGate : CircuitComponent
{
	/// <summary>
	/// Pitch in degrees, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Pitch { get => (float)Number( "Pitch" ); set => Receive( "Pitch", value ); }

	/// <summary>
	/// Yaw in degrees, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Yaw { get => (float)Number( "Yaw" ); set => Receive( "Yaw", value ); }

	/// <summary>
	/// Roll in degrees, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Roll { get => (float)Number( "Roll" ); set => Receive( "Roll", value ); }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Pitch", CircuitType.Number );
		ports.Input( "Yaw", CircuitType.Number );
		ports.Input( "Roll", CircuitType.Number );
		ports.Output( "Out", CircuitType.Angle );
	}

	protected override void Evaluate() => Set( "Out", new Angles( (float)Number( "Pitch" ), (float)Number( "Yaw" ), (float)Number( "Roll" ) ) );
}
