/// <summary>
/// Physics: a driven wheel. Placed on a prop it hangs from it on a suspended Wheel Joint instead of
/// a weld, so a vehicle is one prop with wheels on its sides. Throttle (-1 to 1) drives toward the
/// prop's forward (its left for wheels on the front or back face), whichever side the wheel is on;
/// Brake (0 to 1) overrides it; Steer (-1 to 1, positive is right) turns the wheel once wired.
/// Speed, Rpm and Grounded report what it's doing. Placed on the world it's frozen, like any part.
/// </summary>
[Title( "#circuit.component.wheel" ), Icon( "tire_repair" )]
public sealed class CircuitWheel : CircuitComponent
{
	// Which way the engine's motor and steering angles run, checked by CircuitWheelTests.
	const float SpinSign = -1f;
	const float SteerSign = -1f;
	// The automatic torque speeds the whole build up by this much (units per second squared; gravity is
	// about 800). Much more and a short build lifts its front wheels or flips.
	const float AutoAcceleration = 500f;
	// The engine multiplies a joint's torque by this.
	const float EngineTorqueScale = 40f;

	TimeSince _weighed;
	float _carried;
	int _wheels = 1;

	float ownTopSpeed = 500;
	[Property, ClientEditable, Range( 0, 3000 ), Title( "#circuit.setting.top_speed" )]
	public float TopSpeed { get => ownTopSpeed; set { if ( MayEditSettings( Rpc.Caller ) ) ownTopSpeed = value; } }

	float ownTorque;
	/// <summary>0 matches the torque to the mass of the build.</summary>
	[Property, ClientEditable, Range( 0, 1000000 ), Title( "#circuit.setting.wheel_torque" )]
	public float Torque { get => ownTorque; set { if ( MayEditSettings( Rpc.Caller ) ) ownTorque = value; } }

	float ownBrakeTorque = 500000;
	[Property, ClientEditable, Range( 1, 1000000 ), Title( "#circuit.setting.brake_torque" )]
	public float BrakeTorque { get => ownBrakeTorque; set { if ( MayEditSettings( Rpc.Caller ) ) ownBrakeTorque = value; } }

	float ownMaxSteer = 30;
	[Property, ClientEditable, Range( 0, 60 ), Title( "#circuit.setting.max_steer" )]
	public float MaxSteer { get => ownMaxSteer; set { if ( MayEditSettings( Rpc.Caller ) ) ownMaxSteer = value; } }

	float ownGrip = 1.5f;
	[Property, ClientEditable, Range( 0, 4 ), Title( "#circuit.setting.grip" )]
	public float Grip { get => ownGrip; set { if ( MayEditSettings( Rpc.Caller ) ) ownGrip = value; } }

	float ownSuspension = 4;
	[Property, ClientEditable, Range( 0, 16 ), Title( "#circuit.setting.suspension" )]
	public float Suspension { get => ownSuspension; set { if ( MayEditSettings( Rpc.Caller ) ) ownSuspension = value; } }

	float ownStiffness = 6;
	[Property, ClientEditable, Range( 1, 30 ), Title( "#circuit.setting.stiffness" )]
	public float Stiffness { get => ownStiffness; set { if ( MayEditSettings( Rpc.Caller ) ) ownStiffness = value; } }

	bool ownReversed;
	[Property, ClientEditable, Title( "#circuit.setting.reversed" )]
	public bool Reversed { get => ownReversed; set { if ( MayEditSettings( Rpc.Caller ) ) ownReversed = value; } }

	bool ownToggleOn;
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	readonly CircuitSwitch power = new();


	/// <summary>The hub holding the Wheel Joint, and the drive direction in the prop's space. Saved for copies.</summary>
	[Property, Hide] public GameObject Hub { get; set; }
	[Property, Hide] public Vector3 LocalForward { get; set; }
	[Property, Hide] public Vector3 LocalAxle { get; set; }

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Throttle", CircuitType.Number );
		ports.Input( "Brake", CircuitType.Number );
		ports.Input( "Steer", CircuitType.Number );
		ports.Input( "On", CircuitType.Bool );
		ports.Input( "Reverse", CircuitType.Bool );
		ports.Setting( "TopSpeed", CircuitType.Number );
		ports.Output( "Speed", CircuitType.Number );
		ports.Output( "Rpm", CircuitType.Number );
		ports.Output( "Grounded", CircuitType.Bool );
		ports.Output( "Active", CircuitType.Bool );
		ports.Setting( "Torque", CircuitType.Number );
		ports.Setting( "BrakeTorque", CircuitType.Number );
		ports.Setting( "MaxSteer", CircuitType.Number );
		ports.Setting( "Grip", CircuitType.Number );
	}

	/// <summary>
	/// The throttle it drives with, before the wheel's own direction: a wired On gives full throttle
	/// (or the Throttle wired beside it) and nothing while off.
	/// </summary>
	public float Drive()
	{
		var throttle = (float)Number( "Throttle" );
		if ( IsWired( "On" ) )
		{
			if ( !power.Read( Bool( "On" ), ToggleOn ) ) return 0;
			if ( !IsWired( "Throttle" ) ) throttle = 1;
		}

		throttle = Clean( throttle, -1, 1, 0 );
		return Bool( "Reverse" ) ? -throttle : throttle;
	}

	protected override void Evaluate() => Drive();

	/// <summary>The joint carrying this wheel, or null while it isn't on a prop.</summary>
	public WheelJoint Joint => Hub.IsValid() ? Hub.GetComponent<WheelJoint>() : null;

	public float Radius
	{
		get
		{
			var model = GameObject.GetComponent<ModelRenderer>()?.Model;
			var size = model is null || model.IsError ? 0 : model.Bounds.Size.z * WorldScale.z;
			return size > 1 ? size * 0.5f : 10;
		}
	}

	protected override void OnStart()
	{
		base.OnStart();
		if ( Networking.IsHost ) Mount();
	}

	/// <summary>
	/// Turns the weld the spawn and weld tools make into this wheel's joint, and rounds its collider.
	/// Host only. Returns whether the wheel is on a joint.
	/// </summary>
	public bool Mount()
	{
		if ( !Networking.IsHost ) return false;
		if ( Joint.IsValid() && Joint.Body.IsValid() ) return true;
		var weld = FindWeld( out var chassis );
		if ( weld is null ) return false;

		var axle = WorldRotation.Forward;
		var up = chassis.WorldRotation.Up;
		if ( MathF.Abs( Vector3.Dot( up, axle ) ) > 0.9f ) up = chassis.WorldRotation.Forward;
		var forward = chassis.WorldRotation.Forward;
		if ( MathF.Abs( Vector3.Dot( forward, axle ) ) > 0.7f ) forward = chassis.WorldRotation.Left;
		forward -= axle * Vector3.Dot( forward, axle );
		LocalForward = chassis.WorldRotation.Inverse * forward.Normal;
		LocalAxle = chassis.WorldRotation.Inverse * axle;

		// A tool's weld is a child object made for it; the spawner's sits on the wheel itself.
		if ( weld.GameObject == GameObject ) weld.Destroy();
		else weld.GameObject.Destroy();
		if ( Hub.IsValid() ) Hub.Destroy();

		var radius = Radius;
		var box = GameObject.GetComponent<BoxCollider>();
		if ( box.IsValid() ) box.Destroy();
		var tyre = GameObject.GetComponent<SphereCollider>() ?? GameObject.AddComponent<SphereCollider>();
		tyre.Radius = radius / WorldScale.z;
		tyre.Friction = Math.Clamp( Grip, 0, 4 );

		var body = GameObject.GetComponent<Rigidbody>() ?? GameObject.AddComponent<Rigidbody>();
		body.MassOverride = 20;
		body.MotionEnabled = true;

		Hub = new GameObject( GameObject, true, "circuit_wheel_hub" );
		Hub.Tags.Add( "constraint" );
		// The joint's axle runs along the hub's forward and its suspension along the hub's left, so
		// that left is the prop's up: otherwise steering tilts the wheel instead of turning it.
		Hub.WorldRotation = Rotation.LookAt( -axle, Vector3.Cross( -axle, up ) );
		var joint = Hub.AddComponent<WheelJoint>( false );
		joint.Attachment = Sandbox.Joint.AttachmentMode.Auto;
		joint.EnableCollision = false;
		joint.Body = chassis;
		Fit( joint );
		joint.Enabled = true;
		if ( GameObject.Network.Active ) GameObject.Network.Refresh();
		return true;
	}

	// The spawner welds the wheel itself; the Weld tool welds a child of whichever end was picked
	// first, so the weld may hang under the wheel or under the prop. Circuit's own joins (a latch's)
	// aren't saved and are left alone, so they can still let go.
	FixedJoint FindWeld( out GameObject chassis )
	{
		var welds = GameObject.Components.GetAll<FixedJoint>( FindMode.EverythingInSelfAndDescendants ).ToList();
		var body = GameObject.GetComponent<Rigidbody>();
		if ( body.IsValid() ) welds.AddRange( body.Joints.OfType<FixedJoint>() );

		foreach ( var weld in welds )
		{
			if ( !weld.IsValid() || (weld.GameObject != GameObject && weld.GameObject.Flags.HasFlag( GameObjectFlags.NotSaved )) ) continue;
			var other = Carrier( weld.Body );
			if ( other == GameObject ) other = Carrier( weld.GameObject );
			if ( other is null || other == GameObject || ToolMode.IsWorldObject( other ) || !CircuitMechanism.Allowed( this, other ) ) continue;
			chassis = other;
			return weld;
		}

		chassis = null;
		return null;
	}

	static GameObject Carrier( GameObject end ) =>
		end.IsValid() ? end.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors )?.GameObject ?? end : null;

	// Each wheel's share of the force that moves everything joined to it, weighed again once a second.
	float AutoTorque( GameObject chassis, float radius )
	{
		if ( _carried <= 0 || _weighed > 1 )
		{
			var linked = new LinkedGameObjectBuilder();
			linked.AddConnected( chassis );
			_carried = 0;
			_wheels = 0;
			foreach ( var obj in linked.Objects )
			{
				if ( !obj.IsValid() ) continue;
				// The walk gives root objects; a body or a wheel may sit on a child. A seated player's body is off.
				_carried += obj.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ).Sum( x => x.Mass );
				_wheels += obj.Components.GetAll<CircuitWheel>( FindMode.EnabledInSelfAndDescendants ).Count();
			}
			_weighed = 0;
		}
		return Math.Max( 1, _carried * AutoAcceleration * radius / (EngineTorqueScale * Math.Max( 1, _wheels )) );
	}

	void Fit( WheelJoint joint )
	{
		var travel = Math.Clamp( Suspension, 0, 16 );
		joint.EnableSuspension = travel > 0;
		joint.EnableSuspensionLimit = true;
		joint.SuspensionLimits = new Vector2( -travel, travel );
		joint.SuspensionHertz = Math.Clamp( Stiffness, 1, 30 );
		joint.SuspensionDampingRatio = 0.7f;
		var tyre = GameObject.GetComponent<SphereCollider>();
		if ( tyre.IsValid() ) tyre.Friction = Clean( SettingNumber( "Grip", Grip ), 0, 4, 1.5f );
	}

	protected override void Think( float delta )
	{
		if ( !Networking.IsHost ) return;
		var joint = Joint;
		if ( !joint.IsValid() || !joint.Body.IsValid() )
		{
			// A weld made after placing, by the weld tool, mounts the wheel.
			Mount();
			joint = Joint;
		}
		if ( !joint.IsValid() || !joint.Body.IsValid() )
		{
			Set( "Speed", 0.0 );
			Set( "Rpm", 0.0 );
			Set( "Grounded", false );
			Set( "Active", false );
			return;
		}

		Fit( joint );
		var chassis = joint.Body;
		var frame = chassis.GetComponent<Rigidbody>()?.PhysicsBody?.Rotation ?? chassis.WorldRotation;
		var forward = frame * LocalForward;
		var axle = frame * LocalAxle;
		var up = Vector3.Cross( forward, axle );
		if ( Vector3.Dot( up, frame.Up ) < 0 ) up = -up;
		// Rolling forward spins about up × forward; the motor runs about one side of the axle.
		var side = Vector3.Dot( Vector3.Cross( up, forward ), axle ) >= 0 ? 1f : -1f;

		var allowed = CircuitMechanism.Allowed( this, chassis );
		var throttle = allowed ? Drive() : 0;
		if ( Reversed ) throttle = -throttle;
		var brake = allowed ? Clean( (float)Number( "Brake" ), 0, 1, 0 ) : 0;
		var radius = Radius;
		var body = GameObject.GetComponent<Rigidbody>();
		// The motor can't push harder than the server's cap on what it carries, in the joint's own units.
		var mass = (body?.Mass ?? 0) + (chassis.GetComponent<Rigidbody>()?.Mass ?? 0);
		var cap = Math.Max( 1, mass * CircuitHost.Limits().MaxAcceleration * radius / EngineTorqueScale );

		if ( brake > 0 )
		{
			joint.SpinMotorSpeed = 0;
			joint.MaxSpinTorque = Math.Min( Clean( SettingNumber( "BrakeTorque", BrakeTorque ), 1, 1000000, 1 ) * brake, cap );
			joint.EnableSpinMotor = true;
		}
		else if ( MathF.Abs( throttle ) > 0.01f )
		{
			var speed = Clean( SettingNumber( "TopSpeed", TopSpeed ), 0, 3000, 0 ) * throttle / radius;
			joint.SpinMotorSpeed = speed.RadianToDegree() * side * SpinSign;
			var torque = Clean( SettingNumber( "Torque", Torque ), 0, 1000000, 0 );
			joint.MaxSpinTorque = Math.Min( torque > 0 ? torque : AutoTorque( chassis, radius ), cap );
			joint.EnableSpinMotor = true;
		}
		else joint.EnableSpinMotor = false;

		Set( "Active", brake <= 0 && MathF.Abs( throttle ) > 0.01f );
		var limit = Clean( SettingNumber( "MaxSteer", MaxSteer ), 0, 60, 0 );
		var steers = IsWired( "Steer" ) && limit > 0;
		joint.EnableSteering = steers;
		if ( steers )
		{
			joint.SteeringHertz = 8;
			joint.SteeringDampingRatio = 1;
			joint.MaxSteeringTorque = 500000;
			joint.EnableSteeringLimit = true;
			joint.SteeringLimits = new Vector2( -limit, limit );
			var steer = allowed ? Clean( (float)Number( "Steer" ), -1, 1, 0 ) : 0;
			joint.TargetSteeringAngle = steer * limit * SteerSign;
		}

		var velocity = body?.Velocity ?? Vector3.Zero;
		Set( "Speed", (double)MathF.Round( Vector3.Dot( velocity, forward ), 1 ) );
		Set( "Rpm", (double)MathF.Round( joint.SpinSpeed / 6 * side * SpinSign, 1 ) );
		if ( MayQuery() )
		{
			var centre = body?.PhysicsBody?.Position ?? WorldPosition;
			var ground = Scene.Trace.Sphere( radius * 0.5f, centre, centre - up * (radius * 0.5f + 1.5f) )
				.IgnoreGameObjectHierarchy( GameObject ).IgnoreGameObjectHierarchy( chassis.Root ).Run();
			Set( "Grounded", ground.Hit );
		}
	}
}
