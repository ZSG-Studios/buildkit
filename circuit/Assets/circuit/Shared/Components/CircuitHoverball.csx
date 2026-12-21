/// <summary>
/// Physics: while On is on, holds the prop it's welded to (or itself) at a target height against
/// gravity, like a spring that doesn't bounce. The target starts where it was when On turned on
/// and climbs or sinks at ZVelocity units per second (within the policy's MaxHoverSpeed); the
/// push stays within MaxAcceleration. On, ZVelocity and TargetZ are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.component.hoverball" ), Icon( "flight" )]
public sealed class CircuitHoverball : CircuitComponent
{
	float strength = 5;
	bool wasOn;
	double target;

	/// <summary>
	/// How stiffly it holds the height (1–20).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.strength" ), Range( 1, 20 )]
	public float Strength
	{
		get => strength;
		set => strength = Clean( value, 1, 20, 5 );
	}

	/// <summary>
	/// Holds the height while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool On { get => Bool( "On" ); set => Receive( "On", value ); }

	/// <summary>
	/// How fast the target height moves, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float ZVelocity { get => (float)Number( "ZVelocity" ); set => Receive( "ZVelocity", value ); }

	/// <summary>
	/// The target height, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput TargetZ { get; set; } = new();

	/// <summary>
	/// The height it holds now.
	/// </summary>
	public double Target => target;

	/// <summary>
	/// The force applied last tick. Host only.
	/// </summary>
	public Vector3 LastForce { get; set; }

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "On", CircuitType.Bool );
		ports.Input( "ZVelocity", CircuitType.Number );
		ports.Output( "TargetZ", CircuitType.Number, native: true );
		ports.Output( "Z", CircuitType.Number );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "TargetZ" ? TargetZ : null;

	protected override void Evaluate() => Arm();

	protected override void Think( float delta )
	{
		Arm();
		if ( !wasOn )
		{
			LastForce = Vector3.Zero;
			Set( "Z", Height() );
			return;
		}

		var max = Math.Max( 0, CircuitHost.Limits().MaxHoverSpeed );
		var climb = Math.Clamp( Number( "ZVelocity" ), -max, max );
		if ( float.IsFinite( delta ) && double.IsFinite( climb ) ) target += climb * Math.Max( 0, delta );
		Set( "TargetZ", target );
		Hold();
	}

	/// <summary>
	/// Starts holding at the current height when On turns on.
	/// </summary>
	void Arm()
	{
		var body = CircuitPhysics.Body( this );
		var on = Bool( "On" ) && (!body.IsValid() || CircuitMechanism.Allowed( this, body.GameObject ));
		if ( !on ) LastForce = Vector3.Zero;
		if ( on && !wasOn )
		{
			target = Height();
			Set( "TargetZ", target );
		}

		wasOn = on;
	}

	/// <summary>
	/// Pushes towards the target height for this tick. Host only.
	/// </summary>
	public void Hold()
	{
		var body = CircuitPhysics.Body( this );
		var z = Height();
		Set( "Z", z );
		LastForce = Vector3.Zero;
		if ( !Networking.IsHost || !wasOn || !On || !body.IsValid() || !CircuitMechanism.Allowed( this, body.GameObject ) ) return;

		var gravity = -(Scene.PhysicsWorld?.Gravity.z ?? -800);
		var spring = Strength * Strength * (target - z) - 2 * Strength * body.Velocity.z;
		LastForce = CircuitPhysics.Push( body, Vector3.Up * (float)(gravity + spring) );
	}

	double Height()
	{
		var body = CircuitPhysics.Body( this );
		return body is null ? WorldPosition.z : body.WorldPosition.z;
	}
}
