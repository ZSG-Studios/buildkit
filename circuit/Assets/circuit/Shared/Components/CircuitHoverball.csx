/// <summary>
/// Physics: while On is on, holds the prop it's welded to (or itself), with everything joined to it, at a target height against
/// gravity, like a spring that doesn't bounce. The target starts where it was when On turned on
/// and climbs or sinks at ZVelocity units per second (within the policy's MaxHoverSpeed); the
/// push stays within MaxAcceleration. On, ZVelocity and TargetZ are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.component.hoverball" ), Icon( "flight" )]
public sealed class CircuitHoverball : CircuitComponent
{
	const int MaxAssembly = 64;

	float strength = 5;
	float speed = 100;
	bool wasOn;
	double target;

	/// <summary>How fast Up and Down move the height, in units per second.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.move_speed" ), Range( 1, 1000 )]
	public float Speed
	{
		get => speed;
		set { if ( MayEditSettings( Rpc.Caller ) ) speed = Clean( value, 1, 1000, 100 ); }
	}

	bool ownToggleOn;
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	readonly CircuitSwitch power = new();


	/// <summary>
	/// How stiffly it holds the height (1–20).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.strength" ), Range( 1, 20 )]
	public float Strength
	{
		get => strength;
		set { if ( MayEditSettings( Rpc.Caller ) ) strength = Clean( value, 1, 20, 5 ); }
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

	/// <summary>Says what it waits for while nothing switches it on.</summary>
	public override string Describe() =>
		(WireInto( "On" ) is null && !Wants() ? "Wire On to hover | " : "") + base.Describe();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "On", CircuitType.Bool );
		ports.Input( "ZVelocity", CircuitType.Number );
		ports.Input( "Up", CircuitType.Bool );
		ports.Input( "Down", CircuitType.Bool );
		ports.Input( "Height", CircuitType.Number );
		ports.Setting( "Speed", CircuitType.Number );
		ports.Output( "TargetZ", CircuitType.Number, native: true );
		ports.Output( "Z", CircuitType.Number );
		ports.Output( "Active", CircuitType.Bool );
		ports.Setting( "Strength", CircuitType.Number );
	}

	// With On unwired, wiring Up, Down or Height is enough to switch it on.
	bool Wants() => IsWired( "On" ) || Bool( "On" )
		? power.Read( Bool( "On" ), ToggleOn )
		: IsWired( "Up" ) || IsWired( "Down" ) || IsWired( "Height" ) || power.Read( false, ToggleOn );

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
		var step = Math.Clamp( Math.Abs( SettingNumber( "Speed", (double)Speed ) ), 0, max );
		var climb = Math.Clamp( Number( "ZVelocity" ) + (Bool( "Up" ) ? step : 0) - (Bool( "Down" ) ? step : 0), -max, max );
		var height = Number( "Height" );
		if ( float.IsFinite( delta ) && IsWired( "Height" ) && double.IsFinite( height ) )
			target += Math.Clamp( height - target, -max * Math.Max( 0, delta ), max * Math.Max( 0, delta ) );
		else if ( float.IsFinite( delta ) && double.IsFinite( climb ) ) target += climb * Math.Max( 0, delta );
		Set( "TargetZ", target );
		Hold();
	}

	/// <summary>
	/// Starts holding at the current height when On turns on.
	/// </summary>
	void Arm()
	{
		var body = CircuitPhysics.Body( this );
		var on = Wants() && (!body.IsValid() || CircuitMechanism.Allowed( this, body.GameObject ));
		if ( !on ) LastForce = Vector3.Zero;
		if ( on && !wasOn )
		{
			target = Height();
			Set( "TargetZ", target );
		}

		wasOn = on;
		Set( "Active", on );
	}

	/// <summary>
	/// Pushes towards the target height for this tick. Host only. Everything welded or jointed to
	/// the prop is lifted with the same acceleration, so a load doesn't make it sink and the push
	/// doesn't strain the welds; hoverballs on one build share the weight.
	/// </summary>
	public void Hold()
	{
		var body = CircuitPhysics.Body( this );
		var z = Height();
		Set( "Z", z );
		LastForce = Vector3.Zero;
		if ( !Networking.IsHost || !wasOn || !body.IsValid() || !CircuitMechanism.Allowed( this, body.GameObject ) ) return;

		var gravity = -(Scene.PhysicsWorld?.Gravity.z ?? -800);
		var stiffness = Clean( SettingNumber( "Strength", Strength ), 1, 20, 5 );
		var spring = stiffness * stiffness * (target - z) - 2 * stiffness * body.Velocity.z;
		var assembly = Assembly( body, out var sharing );
		var acceleration = Vector3.Up * (float)(gravity + spring) / sharing;
		foreach ( var part in assembly ) LastForce += CircuitPhysics.Push( part, acceleration );
	}

	/// <summary>
	/// The moving bodies joined to <paramref name="body"/>, itself included, and how many
	/// hoverballs are holding them. Ropes and springs don't count: what hangs from one swings free.
	/// </summary>
	List<Rigidbody> Assembly( Rigidbody body, out int sharing )
	{
		var found = new List<Rigidbody> { body };
		sharing = 0;
		for ( var i = 0; i < found.Count && found.Count < MaxAssembly; i++ )
		{
			var ball = found[i].GameObject.Components.Get<CircuitHoverball>( FindMode.EverythingInSelf );
			if ( ball.IsValid() && ball.wasOn ) sharing++;

			foreach ( var joint in found[i].Joints )
			{
				if ( !joint.IsValid() || joint is SpringJoint ) continue;
				foreach ( var end in new[] { joint.Object1, joint.Object2 } )
				{
					var other = end.IsValid() ? end.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors ) : null;
					if ( other.IsValid() && other.MotionEnabled && !found.Contains( other ) ) found.Add( other );
				}
			}
		}

		// A ball with no body of its own holds its prop without being one of them.
		if ( !found.Any( x => x.GameObject == GameObject ) ) sharing++;
		sharing = Math.Max( 1, sharing );
		return found;
	}

	double Height()
	{
		var body = CircuitPhysics.Body( this );
		return body is null ? WorldPosition.z : body.WorldPosition.z;
	}
}
