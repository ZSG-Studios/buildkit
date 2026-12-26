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
	public float Pitch
	{
		get => (float)Number( "Pitch" );
		set
		{
			var first = typedPitch.Fed();
			Receive( "Pitch", value );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// Yaw in degrees, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Yaw
	{
		get => (float)Number( "Yaw" );
		set
		{
			var first = typedYaw.Fed();
			Receive( "Yaw", value );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// Roll in degrees, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Roll
	{
		get => (float)Number( "Roll" );
		set
		{
			var first = typedRoll.Fed();
			Receive( "Roll", value );
			if ( first ) Refresh();
		}
	}

	readonly CircuitTypedInput typedPitch = new();

	/// <summary>Pitch while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.pitch" )]
	public string PitchValue { get => typedPitch.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedPitch.Type( this, "Pitch", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedYaw = new();

	/// <summary>Yaw while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.yaw" )]
	public string YawValue { get => typedYaw.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedYaw.Type( this, "Yaw", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedRoll = new();

	/// <summary>Roll while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.roll" )]
	public string RollValue { get => typedRoll.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedRoll.Type( this, "Roll", value ) ) Refresh(); } }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Pitch", CircuitType.Number );
		ports.Input( "Yaw", CircuitType.Number );
		ports.Input( "Roll", CircuitType.Number );
		ports.Output( "Out", CircuitType.Angle );
	}

	protected override void Evaluate()
	{
		typedPitch.Apply( this, "Pitch" );
		typedYaw.Apply( this, "Yaw" );
		typedRoll.Apply( this, "Roll" );
		Set( "Out", new Angles( (float)Number( "Pitch" ), (float)Number( "Yaw" ), (float)Number( "Roll" ) ) );
	}
}
