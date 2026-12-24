using System.Text.Json.Nodes;

/// <summary>
/// Wheels on real physics: placed by the spawner on a prop's sides, driven by real wires, then the
/// physics world is stepped. Checks the prop actually moves, turns, brakes and reverses.
/// Then the settings are changed live through the Wire sheet's own path, and the car is driven by a
/// Seat Controller on a chair welded to it.
/// The first call builds the car and answers WAIT: the engine makes a joint a frame after it's
/// added. Calling it with a top speed of 0 (RunWith) must fail, showing the drive checks can.
/// </summary>
public sealed class CircuitWheelTests
{
	const float Step = 1f / 50f;

	static readonly CircuitWheelTests test = new();
	CircuitTestRig rig;
	CircuitCheck check;
	GameObject chassis;
	GameObject loose;
	GameObject sled, welded, weldedBack, chair;
	CircuitPodController pod;
	CircuitComponent throttle, brake, steer;
	readonly List<CircuitWheel> wheels = new();
	int waited;

	public static string Run() => test.Advance( 400 );

	public static string RunWith( float topSpeed ) => test.Advance( topSpeed );

	public static string Cleanup()
	{
		test.rig?.Dispose();
		test.rig = null;
		test.wheels.Clear();
		test.waited = 0;
		return "";
	}

	string Advance( float topSpeed )
	{
		if ( rig is null )
		{
			Build( topSpeed );
			return "WAIT";
		}
		if ( wheels.Count == 4 && wheels.Any( w => !w.Joint.IsValid() ) && ++waited < 30 ) return "WAIT";
		if ( wheels.Count == 4 && ++waited < 2 ) return "WAIT";
		if ( wheels.Count == 4 ) Drive();
		return check.Result();
	}

	GameObject Place( Vector3 at, Vector3 normal, GameObject on )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = "physics.wheel", Label = "", TvScale = 1,
			Surface = new Transform( at, Rotation.LookAt( normal, Vector3.Up ) ), WeldTo = on
		} );
		check.True( result.Ok, $"a wheel places: {result.Reason}" );
		if ( !result.Ok ) return null;
		rig.Keep( result.Object );
		Ownable.Set( result.Object, Connection.Local );
		result.Object.Enabled = true;
		return result.Object;
	}

	void Simulate( float seconds )
	{
		var scene = Game.ActiveScene;
		for ( var i = 0; i < (int)(seconds / Step); i++ )
		{
			rig.Run( 1, Step );
			scene.PhysicsWorld.Step( Step, 4 );
		}
	}

	// The shape of Sandbox's Weld tool: a child of each end, the joint on the first pick's.
	static void ToolWeld( GameObject first, GameObject second )
	{
		var end = new GameObject( second, true, "weld" );
		var start = new GameObject( first, false, "weld" );
		var joint = start.AddComponent<FixedJoint>();
		joint.Attachment = Sandbox.Joint.AttachmentMode.Auto;
		joint.Body = end;
		start.Enabled = true;
	}

	static void Set( CircuitComponent source, double value ) => ((CircuitConstant)source).Value = (float)value;

	// Placed while building: the welds are made a frame later, and the contraption walk reads them.
	void Sit()
	{
		var top = chassis.WorldPosition + chassis.WorldRotation.Up * 4;
		chair = GameObject.Clone( "entities/sents/chairs/plastic-chair.prefab",
			new CloneConfig { Transform = new Transform( top, chassis.WorldRotation ), StartEnabled = true } );
		rig.Keep( chair );
		Ownable.Set( chair, Connection.Local );
		foreach ( var seated in chair.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) ) seated.MassOverride = 10;
		CircuitPhysics.Join( chair, chassis, true );

		CircuitLimits.Reset();
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = "input.pod", Label = "", TvScale = 1,
			Surface = new Transform( top + chassis.WorldRotation.Forward * -25, Rotation.LookAt( Vector3.Up, Vector3.Forward ) ), WeldTo = chassis
		} );
		check.True( result.Ok, $"a seat controller places: {result.Reason}" );
		if ( !result.Ok ) return;
		rig.Keep( result.Object );
		Ownable.Set( result.Object, Connection.Local );
		result.Object.Enabled = true;
		pod = result.Object.GetComponent<CircuitPodController>();
	}

	void Build( float topSpeed )
	{
		rig = new CircuitTestRig();
		check = new CircuitCheck();
		var origin = new Vector3( 3000, -3000, 2500 );
		var floor = rig.Object( "circuit_test_floor", origin + new Vector3( 0, 0, -30 ) );
		floor.AddComponent<BoxCollider>().Scale = new Vector3( 4000, 4000, 20 );
		chassis = rig.Object( "circuit_test_chassis", origin );
		chassis.AddComponent<BoxCollider>().Scale = new Vector3( 80, 40, 8 );
		var body = chassis.AddComponent<Rigidbody>();
		body.MassOverride = 100;
		body.MotionEnabled = false;
		Ownable.Set( chassis, Connection.Local );

		foreach ( var x in new[] { 30f, -30f } )
			foreach ( var y in new[] { 1f, -1f } )
			{
				var go = Place( origin + new Vector3( x, y * 20, 0 ), new Vector3( 0, y, 0 ), chassis );
				if ( go is null ) return;
				var wheel = go.GetComponent<CircuitWheel>();
				wheel.TopSpeed = topSpeed;
				wheels.Add( wheel );
			}
		Sit();
		loose = Place( origin + new Vector3( 0, 800, 100 ), Vector3.Forward, null );

		// Two wheels placed on the world, then welded to a second prop the way the Weld tool does it,
		// picking the wheel first and then the prop first.
		sled = rig.Object( "circuit_test_sled", origin + new Vector3( 0, -800, 100 ) );
		sled.AddComponent<BoxCollider>().Scale = new Vector3( 80, 40, 8 );
		sled.AddComponent<Rigidbody>().MotionEnabled = false;
		Ownable.Set( sled, Connection.Local );
		welded = Place( sled.WorldPosition + new Vector3( 0, 40, 0 ), Vector3.Left, null );
		weldedBack = Place( sled.WorldPosition + new Vector3( 0, -40, 0 ), Vector3.Right, null );
		if ( welded is null || weldedBack is null ) return;
		ToolWeld( welded, sled );
		ToolWeld( sled, weldedBack );

		throttle = rig.Spawn( "input.constant", origin + new Vector3( 0, 500, 100 ) );
		brake = rig.Spawn( "input.constant", origin + new Vector3( 0, 520, 100 ) );
		steer = rig.Spawn( "input.constant", origin + new Vector3( 0, 540, 100 ) );
		foreach ( var source in new[] { throttle, brake, steer } ) Ownable.Set( source.GameObject, Connection.Local );
		for ( var i = 0; i < 4; i++ )
		{
			check.True( rig.Wire( throttle, "Out", wheels[i], "Throttle" ) is null, "throttle wires" );
			check.True( rig.Wire( brake, "Out", wheels[i], "Brake" ) is null, "brake wires" );
			if ( i < 2 ) check.True( rig.Wire( steer, "Out", wheels[i], "Steer" ) is null, "steer wires" );
		}
	}

	void Stop()
	{
		Set( throttle, 0 );
		Set( steer, 0 );
		Set( brake, 1 );
		Simulate( 1.5f );
		Set( brake, 0 );
	}

	static void Apply( Component part, string settings )
	{
		var wheel = (CircuitWheel)part;
		foreach ( var field in JsonNode.Parse( settings ).AsObject() )
		{
			if ( field.Key == "Reversed" ) { wheel.Reversed = Json.FromNode<bool>( field.Value ); continue; }
			var value = Json.FromNode<float>( field.Value );
			if ( field.Key == "TopSpeed" ) wheel.TopSpeed = value;
			else if ( field.Key == "Torque" ) wheel.Torque = value;
			else if ( field.Key == "BrakeTorque" ) wheel.BrakeTorque = value;
			else if ( field.Key == "MaxSteer" ) wheel.MaxSteer = value;
			else if ( field.Key == "Grip" ) wheel.Grip = value;
			else if ( field.Key == "Suspension" ) wheel.Suspension = value;
			else if ( field.Key == "Stiffness" ) wheel.Stiffness = value;
		}
	}

	// The Wire sheet's draft, its changed-fields patch and the host's settings check, on a car that is already built.
	void LiveEdit( float topSpeed )
	{
		var body = chassis.GetComponent<Rigidbody>();
		foreach ( var wheel in wheels )
		{
			var joint = wheel.Joint;
			var wire = wheel.WireInto( "Throttle" );
			var draft = CircuitCatalogSheet.LiveDraft( wheel );
			var sheet = draft is null ? null : CircuitPartSettings.For( draft ) as CircuitWheelDraft;
			check.True( sheet is not null, "Wire offers the wheel's settings" );
			if ( sheet is null ) return;
			check.True( sheet.TopSpeed == topSpeed && sheet.Suspension == 4 && !sheet.Reversed, "the sheet shows the placed wheel's values" );

			var before = draft.Settings;
			sheet.TopSpeed = 150;
			sheet.Torque = 120000;
			sheet.BrakeTorque = 400000;
			sheet.MaxSteer = 0;
			sheet.Grip = 2;
			sheet.Suspension = 0;
			sheet.Stiffness = 12;
			sheet.Reversed = true;
			CircuitLimits.Reset();
			var refusal = CircuitWireSettings.Apply( new CircuitEditRequest
			{
				Caller = Connection.Local, Target = wheel, Entry = wheel.CatalogId,
				Settings = CircuitWireToolSheet.Changes( before, draft.Settings ),
				Hooks = new CircuitPlaceHooks { Apply = ( part, settings ) => Apply( part, settings ) }
			} );
			check.True( refusal is null, $"a live edit is accepted: {refusal}" );
			check.True( wheel.Joint == joint && wheel.WireInto( "Throttle" ) == wire, "the edit keeps the joint and the wire" );
		}

		check.True( !CircuitWireSettings.Accepts( throttle, "{\"TopSpeed\":1}" ) &&
			!CircuitWireSettings.Accepts( wheels[0], "{\"TopSpeed\":\"fast\"}" ), "wheel settings are refused elsewhere and with the wrong type" );

		Set( throttle, 1 );
		Set( steer, 1 );
		var start = body.PhysicsBody.Position;
		var heading = body.PhysicsBody.Rotation.Forward;
		var yaw = body.PhysicsBody.Rotation.Yaw();
		Simulate( 1.5f );
		var first = wheels[0];
		var tyre = first.GameObject.GetComponent<SphereCollider>();
		check.True( tyre.IsValid() && tyre.Friction == 2 && !first.Joint.EnableSuspension && first.Joint.SuspensionHertz == 12,
			"grip and suspension reach the physics" );
		var moved = Vector3.Dot( body.PhysicsBody.Position - start, heading );
		var speed = body.PhysicsBody.Velocity.Length;
		check.True( moved < -50, $"reversed drives it backward, moved {moved:0}" );
		check.True( speed > 60 && speed < 200, $"the new top speed holds it near 150, going {speed:0}" );
		var turned = MathX.DeltaDegrees( yaw, body.PhysicsBody.Rotation.Yaw() );
		check.True( MathF.Abs( turned ) < 6, $"no steering angle means no turn, yaw changed {turned:0}" );

		foreach ( var wheel in wheels )
		{
			wheel.TopSpeed = topSpeed;
			wheel.MaxSteer = 30;
			wheel.Grip = 1.5f;
			wheel.Suspension = 4;
			wheel.Stiffness = 6;
			wheel.Reversed = false;
		}
	}

	// A chair and a Seat Controller welded to the prop, two Subtract gates, no chip.
	void Seat()
	{
		var body = chassis.GetComponent<Rigidbody>();
		var top = chassis.WorldPosition + chassis.WorldRotation.Up * 4;
		if ( !pod.IsValid() ) return;

		var drive = rig.Spawn( "gate.subtract", top + new Vector3( 0, 560, 100 ) );
		var turn = rig.Spawn( "gate.subtract", top + new Vector3( 0, 580, 100 ) );
		Ownable.Set( drive.GameObject, Connection.Local );
		Ownable.Set( turn.GameObject, Connection.Local );
		void Wire( CircuitComponent source, string output, CircuitComponent target, string input )
		{
			CircuitLimits.Reset();
			var refusal = rig.Wire( source, output, target, input );
			check.True( refusal is null, $"{output} wires to {input}: {refusal}" );
		}
		Wire( pod, "Forward", drive, "A" );
		Wire( pod, "Backward", drive, "B" );
		Wire( pod, "Right", turn, "A" );
		Wire( pod, "Left", turn, "B" );
		for ( var i = 0; i < 4; i++ )
		{
			Wire( drive, "Out", wheels[i], "Throttle" );
			Wire( pod, "Jump", wheels[i], "Brake" );
			if ( i < 2 ) Wire( turn, "Out", wheels[i], "Steer" );
		}

		// What the control system walks from an occupied chair.
		var linked = new LinkedGameObjectBuilder();
		linked.AddConnected( chair );
		check.True( linked.Objects.Contains( pod.GameObject ), "the chair reaches the seat controller" );
		check.True( wheels.All( w => linked.Objects.Contains( w.GameObject ) ), "the chair's contraption includes all four wheels" );

		var driver = rig.Object( "circuit_test_driver", top );
		void Keys( float seconds, string held )
		{
			pod.Drive( driver, action => held.Split( ' ' ).Contains( action ), Angles.Zero );
			Simulate( seconds );
		}

		var start = body.PhysicsBody.Position;
		var heading = body.PhysicsBody.Rotation.Forward;
		Keys( 1.5f, "Forward" );
		var ahead = Vector3.Dot( body.PhysicsBody.Position - start, heading );
		check.True( ahead > 150, $"the driver's Forward drives it, moved {ahead:0}" );
		var yaw = body.PhysicsBody.Rotation.Yaw();
		Keys( 1, "Forward Right" );
		var turned = MathX.DeltaDegrees( yaw, body.PhysicsBody.Rotation.Yaw() );
		check.True( turned < -10, $"the driver's Right turns it right, yaw changed {turned:0}" );
		Keys( 1.5f, "Jump" );
		check.True( body.PhysicsBody.Velocity.Length < 40, $"the driver's Jump brakes it, still {body.PhysicsBody.Velocity.Length:0}" );
		Keys( 0.5f, "Backward" );
		pod.Drive( null, null, Angles.Zero );
		Simulate( 0.1f );
		check.True( CircuitTestRig.Number( drive ) == 0, "getting up lets go of the throttle" );
	}

	// Automatic torque follows the whole build's mass, and a huge setting stays under the server's cap.
	void Torques()
	{
		var wheel = wheels[0];
		var linked = new LinkedGameObjectBuilder();
		linked.AddConnected( chassis );
		var carried = linked.Objects.Sum( o => o.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ).Sum( x => x.Mass ) );
		var expected = carried * 500 * wheel.Radius / (40 * 4);
		check.True( carried > 150, $"the whole build is weighed, {carried:0}" );
		check.True( MathF.Abs( wheel.Joint.MaxSpinTorque - expected ) < expected * 0.02f, $"automatic torque follows the mass, {wheel.Joint.MaxSpinTorque:0} for {expected:0}" );

		wheel.Torque = 1000000;
		rig.Run( 1, Step );
		var mass = wheel.GameObject.GetComponent<Rigidbody>().Mass + chassis.GetComponent<Rigidbody>().Mass;
		var cap = mass * CircuitHost.Limits().MaxAcceleration * wheel.Radius / 40;
		check.True( wheel.Joint.MaxSpinTorque <= cap * 1.01f, $"a huge torque stays under the server's cap, {wheel.Joint.MaxSpinTorque:0} over {cap:0}" );
		wheel.Torque = 0;
	}

	void Drive()
	{
		var body = chassis.GetComponent<Rigidbody>();
		body.MotionEnabled = true;
		Simulate( 1.5f );
		var first = wheels[0];
		check.True( first.Joint.IsValid() && first.Joint.Body == chassis, "the wheel hangs from the prop on a wheel joint" );
		check.True( !first.GameObject.Components.Get<FixedJoint>( FindMode.EverythingInSelf ).IsValid(), "not welded" );
		check.True( first.GameObject.GetComponent<SphereCollider>().IsValid() && !first.GameObject.GetComponent<BoxCollider>().IsValid(), "it has a round collider" );
		foreach ( var wheel in wheels ) check.True( CircuitTestRig.Bool( wheel, "Grounded" ), "a resting wheel is on the ground" );

		var start = body.PhysicsBody.Position;
		Set( throttle, 1 );
		Simulate( 2 );
		var driven = body.PhysicsBody.Position - start;
		check.True( driven.x > 200, $"full throttle drives it forward, moved {driven.x:0}" );
		check.True( MathF.Abs( driven.y ) < MathF.Abs( driven.x ) * 0.25f, $"both sides drive the same way, drifted {driven.y:0}" );
		foreach ( var wheel in wheels ) check.True( CircuitTestRig.Number( wheel, "Speed" ) > 100 && CircuitTestRig.Number( wheel, "Rpm" ) > 30, $"speed and rpm report it, {CircuitTestRig.Number( wheel, "Speed" )} {CircuitTestRig.Number( wheel, "Rpm" )}" );
		Torques();

		Set( throttle, 0 );
		Set( brake, 1 );
		Simulate( 1.5f );
		check.True( body.PhysicsBody.Velocity.Length < 40, $"the brake stops it, still {body.PhysicsBody.Velocity.Length:0}" );

		Set( brake, 0 );
		Set( throttle, -1 );
		var before = body.PhysicsBody.Position;
		var heading = body.PhysicsBody.Rotation.Forward;
		Simulate( 1.5f );
		var back = Vector3.Dot( body.PhysicsBody.Position - before, heading );
		check.True( back < -100, $"negative throttle reverses, moved {back:0}" );

		Set( throttle, 0 );
		Set( brake, 1 );
		Simulate( 1.5f );
		Set( brake, 0 );
		Set( steer, 1 );
		Set( throttle, 0.5 );
		var yaw = body.PhysicsBody.Rotation.Yaw();
		Simulate( 1 );
		var turned = MathX.DeltaDegrees( yaw, body.PhysicsBody.Rotation.Yaw() );
		check.True( turned < -10, $"positive steer turns right, yaw changed {turned:0}" );

		Stop();
		LiveEdit( topSpeed: first.TopSpeed );
		Stop();
		Seat();
		Stop();

		// Lifted clear of the ground, it reports so.
		// The wheels go too: moving only the prop would tear its joints apart.
		foreach ( var part in wheels.Select( w => w.GameObject.GetComponent<Rigidbody>() ).Append( body ) )
		{
			part.PhysicsBody.Position += Vector3.Up * 500;
			part.PhysicsBody.Velocity = Vector3.Zero;
		}
		Simulate( 0.1f );
		check.True( !CircuitTestRig.Bool( first, "Grounded" ), "a wheel in the air isn't on the ground" );

		foreach ( var go in new[] { welded, weldedBack } )
		{
			var joint = go.GetComponent<CircuitWheel>().Joint;
			check.True( joint.IsValid() && joint.Body == sled,
				go == welded ? "a wheel welded to a prop mounts on it" : "a wheel a prop was welded to mounts on the prop" );
			check.True( !go.Components.GetAll<FixedJoint>( FindMode.EverythingInSelfAndDescendants ).Any(), "the tool's weld is gone" );
		}

		if ( loose.IsValid() )
			check.True( !loose.GetComponent<CircuitWheel>().Joint.IsValid() && !loose.GetComponent<Rigidbody>().MotionEnabled, "placed on the world it stays frozen" );
	}
}
