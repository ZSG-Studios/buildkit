/// <summary>
/// Physics: pushes the prop it's welded to (or itself) every tick by the Force vector times
/// Multiplier (1 until wired), as an acceleration in units per second squared. Force is in its own directions
/// (forward, left, up) by default, or the world's. The push stays within the policy's MaxAcceleration.
/// Multiplier is also a Sandbox signal input.
///
/// The everyday controls: On, Power (1 is the Thrust setting, -1 the same backwards) and Reverse,
/// pushing out of its nose. With Thrust left at 0, a wired On or Power pushes with DefaultThrust, so
/// one button makes it fly. With none of them wired it behaves as it always has.
/// </summary>
[Title( "#circuit.component.vector_thruster" ), Icon( "rocket_launch" )]
public sealed class CircuitVectorThruster : CircuitComponent
{
	/// <summary>The push On or Power asks for while the Thrust setting is 0; gravity is 800.</summary>
	public const float DefaultThrust = 1500;

	bool relative = true;
	bool scaled;

	bool ownToggleOn;
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	readonly CircuitSwitch power = new();


	/// <summary>
	/// Whether Force is in its own directions rather than the world's.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => relative;
		set { if ( MayEditSettings( Rpc.Caller ) ) relative = value; }
	}

	float ownThrust;
	/// <summary>
	/// Force used while the Force input is unwired: an acceleration out of the thruster's face,
	/// negative into it. 0 by default.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.thrust" ), Range( -10000, 10000 )]
	public float Thrust { get => ownThrust; set { if ( MayEditSettings( Rpc.Caller ) ) ownThrust = value; } }

	bool ownAtMount;
	/// <summary>
	/// Push at the thruster's own position instead of the prop's centre, so it can turn a build.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.at_mount" )]
	public bool AtMount { get => ownAtMount; set { if ( MayEditSettings( Rpc.Caller ) ) ownAtMount = value; } }

	/// <summary>
	/// Scales Force, as a stock Sandbox signal input. Until it's wired or set it counts as 1.
	/// </summary>
	[SignalInput]
	public float Multiplier
	{
		get => (float)Number( "Multiplier" );
		set
		{
			scaled = true;
			Receive( "Multiplier", value );
		}
	}

	/// <summary>
	/// What Force is multiplied by now: the Multiplier input once it's wired or set, else 1.
	/// </summary>
	public double Scale => scaled || WireInto( "Multiplier" ) is not null ? Number( "Multiplier" ) : 1;

	/// <summary>
	/// The force applied last tick. Host only.
	/// </summary>
	public Vector3 LastForce { get; set; }

	public override bool Thinks => true;

	/// <summary>Says why it is not pushing.</summary>
	public override string Describe() =>
		(Wanted().IsNearZeroLength && WireInto( "Force" ) is null && WireInto( "On" ) is null ? "Wire On to fly | " : "") + (CircuitPhysics.Body( this ) is { } body && body.IsValid() && !body.MotionEnabled ? "Frozen: weld it to a loose prop | " : "") + base.Describe();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Force", CircuitType.Vector );
		ports.Input( "Multiplier", CircuitType.Number );
		ports.Input( "On", CircuitType.Bool );
		ports.Input( "Power", CircuitType.Number );
		ports.Input( "Reverse", CircuitType.Bool );
		ports.Output( "Active", CircuitType.Bool );
		ports.Output( "Thrust", CircuitType.Number );
		ports.Setting( "Thrust", CircuitType.Number );
		ports.Setting( "AtMount", CircuitType.Bool );
	}

	/// <summary>Whether it is switched on: always while On is unwired.</summary>
	public bool Running() => !IsWired( "On" ) || power.Read( Bool( "On" ), ToggleOn );

	// A press can be over before the next tick, so the switch is read on every change.
	protected override void Evaluate() => Running();

	/// <summary>
	/// The acceleration it asks for now, in world directions, before the cap.
	/// </summary>
	public Vector3 Wanted()
	{
		if ( !Running() ) return Vector3.Zero;

		var amount = (float)Scale;
		if ( IsWired( "Power" ) ) amount *= (float)Number( "Power" );
		if ( Bool( "Reverse" ) ) amount = -amount;
		if ( !float.IsFinite( amount ) ) return Vector3.Zero;

		var input = Vector( "Force" );
		if ( input.IsNearZeroLength && WireInto( "Force" ) is null )
		{
			var thrust = SettingNumber( "Thrust", Thrust );
			thrust = float.IsFinite( thrust ) ? thrust : 0f;
			if ( thrust == 0 && (IsWired( "On" ) || IsWired( "Power" )) ) thrust = DefaultThrust;
			return WorldRotation.Forward * (thrust * amount);
		}

		var force = input * amount;
		return Relative ? WorldRotation * force : force;
	}

	protected override void Think( float delta ) => Push();

	/// <summary>
	/// Pushes for this tick. Host only.
	/// </summary>
	public void Push()
	{
		if ( !Networking.IsHost ) return;
		var body = CircuitPhysics.Body( this );
		LastForce = body.IsValid() && CircuitMechanism.Allowed( this, body.GameObject )
			? Apply( body ) : Vector3.Zero;
		var along = LastForce.IsNearZeroLength ? 0f : Vector3.Dot( LastForce, WorldRotation.Forward ) / body.Mass;
		Set( "Active", !LastForce.IsNearZeroLength );
		Set( "Thrust", (double)MathF.Round( along ) );
	}

	Vector3 Apply( Rigidbody body )
	{
		if ( !SettingBool( "AtMount", AtMount ) ) return CircuitPhysics.Push( body, Wanted() );

		var force = CircuitPhysics.Cap( Wanted() ) * body.Mass;
		if ( force.IsNearZeroLength ) return Vector3.Zero;

		body.ApplyForceAt( WorldPosition, force );
		return force;
	}
}
