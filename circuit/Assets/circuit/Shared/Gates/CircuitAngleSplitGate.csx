/// <summary>
/// Vector: Pitch, Yaw and Roll = the parts of In, in degrees. All three are also Sandbox signal outputs.
/// </summary>
[Title( "#circuit.gate.angle_split" ), Icon( "3d_rotation" )]
public sealed class CircuitAngleSplitGate : CircuitComponent
{
	/// <summary>
	/// Pitch, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Pitch { get; set; } = new();

	/// <summary>
	/// Yaw, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Yaw { get; set; } = new();

	/// <summary>
	/// Roll, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Roll { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "In", CircuitType.Angle );
		ports.Output( "Pitch", CircuitType.Number, () => Pitch );
		ports.Output( "Yaw", CircuitType.Number, () => Yaw );
		ports.Output( "Roll", CircuitType.Number, () => Roll );
	}

	protected override void Evaluate()
	{
		var angle = Angle( "In" );
		Set( "Pitch", (double)angle.pitch );
		Set( "Yaw", (double)angle.yaw );
		Set( "Roll", (double)angle.roll );
	}
}
