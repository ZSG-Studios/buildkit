public enum CircuitMotionFace { Position, Rotation, Speed }

/// <summary>
/// Sensor: where it is in the world, every tick. X, Y and Z are also Sandbox signal outputs.
/// </summary>
[Title( "#circuit.component.gps" ), Icon( "my_location" )]
public sealed class CircuitGps : CircuitComponent
{
	/// <summary>
	/// The X coordinate, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput X { get; set; } = new();

	/// <summary>
	/// The Y coordinate, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Y { get; set; } = new();

	/// <summary>
	/// The Z coordinate (height), as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Z { get; set; } = new();

	/// <summary>
	/// The pitch, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Pitch { get; set; } = new();

	/// <summary>
	/// The yaw, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Yaw { get; set; } = new();

	/// <summary>
	/// The roll, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Roll { get; set; } = new();

	CircuitMotionFace ownReadoutMode;
	[Property, ClientEditable, Title( "#circuit.setting.motion_face" )]
	public CircuitMotionFace ReadoutMode { get => ownReadoutMode; set { if ( MayEditSettings( Rpc.Caller ) ) ownReadoutMode = value; } }
	bool relative;
	bool measured;
	Vector3 last;

	/// <summary>
	/// Whether Velocity is in its own directions (forward, left, up) rather than the world's.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => relative;
		set { if ( MayEditSettings( Rpc.Caller ) ) relative = value; }
	}

	/// <summary>
	/// The speed, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Speed { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Output( "Angle", CircuitType.Angle );
		ports.Output( "Pitch", CircuitType.Number, native: true );
		ports.Output( "Yaw", CircuitType.Number, native: true );
		ports.Output( "Roll", CircuitType.Number, native: true );
		ports.Output( "Speed", CircuitType.Number, native: true );
		ports.Output( "Velocity", CircuitType.Vector );
		ports.Output( "Position", CircuitType.Vector );
		ports.Output( "X", CircuitType.Number, native: true );
		ports.Output( "Y", CircuitType.Number, native: true );
		ports.Output( "Z", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "X": return X;
			case "Y": return Y;
			case "Z": return Z;
			case "Pitch": return Pitch;
			case "Yaw": return Yaw;
			case "Roll": return Roll;
			case "Speed": return Speed;
			default: return null;
		}
	}

	protected override void Evaluate() => Measure();

	protected override void Think( float delta )
	{
		Measure();
		var position = WorldPosition;
		if ( !measured || delta <= 0 )
		{
			measured = true;
			last = position;
			return;
		}

		var velocity = (position - last) / delta;
		last = position;
		Set( "Velocity", Relative ? WorldRotation.Inverse * velocity : velocity );
		Set( "Speed", (double)velocity.Length );
	}

	void Measure()
	{
		var angles = WorldRotation.Angles();
		Set( "Angle", angles );
		Set( "Pitch", (double)angles.pitch );
		Set( "Yaw", (double)angles.yaw );
		Set( "Roll", (double)angles.roll );
		var position = WorldPosition;
		Set( "Position", position );
		Set( "X", (double)position.x );
		Set( "Y", (double)position.y );
		Set( "Z", (double)position.z );
	}
}
