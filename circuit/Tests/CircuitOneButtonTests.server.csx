/// <summary>
/// Every part that does something, run with one button and one number: it starts, the number
/// changes what it does, it stops, and Active says which.
/// </summary>
public static class CircuitOneButtonTests
{
	// Part id and its plain amount.
	static readonly string[] Parts =
	{
		"physics.forcer:Strength", "physics.vector_thruster:Power", "physics.hoverball:Speed",
		"physics.servo:Speed", "physics.hydraulic:Speed", "physics.magnet:Strength",
		"physics.weight:Mass", "physics.latch:Range", "physics.wheel:TopSpeed"
	};

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var player = Player.FindForConnection( Connection.Local );
		var at = (player.IsValid() ? player.WorldPosition : Vector3.Zero) + new Vector3( 500, 0, 300 );
		try
		{
			CircuitLimits.Reset();
			Part( check, "Shapes", () => Shapes( check, rig ) );
			Part( check, "Thruster", () => Thruster( check, rig, at ) );
			Part( check, "Forcer", () => Forcer( check, rig, at + Vector3.Left * 300 ) );
			Part( check, "Hoverball", () => Hoverball( check, rig, at + Vector3.Left * 600 ) );
			Part( check, "Weight", () => Weight( check, rig, at + Vector3.Left * 900 ) );
			Part( check, "Magnet", () => Magnet( check, rig, at + Vector3.Left * 1200 ) );
			Part( check, "Latch", () => Latch( check, rig, at + Vector3.Left * 1500 ) );
			Part( check, "Servo", () => Servo( check, rig, at + Vector3.Left * 1800 ) );
			Part( check, "Hydraulic", () => Hydraulic( check, rig, at + Vector3.Left * 2100 ) );
			Part( check, "Wheel", () => Wheel( check, rig, at + Vector3.Left * 2400 ) );
		}
		finally
		{
			CircuitLimits.Reset();
			sources.Clear();
			rig.Dispose();
		}

		return check.Result();
	}

	// A part that throws says which it was, and the others are still tried.
	static void Part( CircuitCheck check, string name, Action run )
	{
		try { run(); }
		catch ( Exception e ) { check.True( false, $"{name} threw: {e.Message}" ); }
	}

	static void Shapes( CircuitCheck check, CircuitTestRig rig )
	{
		foreach ( var pair in Parts )
		{
			var split = pair.IndexOf( ':' );
			string id = pair.Substring( 0, split ), amount = pair.Substring( split + 1 );
			var part = rig.Spawn( id );
			check.Equal( CircuitType.Bool, part.Ports.FindInput( "On" )?.Type, $"{id} has an On button" );
			check.Equal( CircuitType.Number, part.Ports.FindInput( amount )?.Type, $"{id} has one number, {amount}" );
			check.Equal( CircuitType.Bool, part.Ports.FindOutput( "Active" )?.Type, $"{id} says Active" );
		}
	}

	// Wires a real button-like source so the part sees On as wired, not only fed.
	static CircuitConnectProbe Button( CircuitCheck check, CircuitTestRig rig, CircuitComponent part )
	{
		var button = CircuitConnectProbe.Make( rig );
		check.Equal( null, rig.Wire( button, "OBool", part, "On" ), $"{part.CatalogId}: a button wires into On" );
		return button;
	}

	static void Press( CircuitTestRig rig, CircuitConnectProbe button, bool on )
	{
		CircuitSystem.Step( 0 );
		button.Say( "OBool", CircuitValue.Of( on ) );
		rig.Run( 3, 0.05f );
	}

	// An amount or a switch counts only through a wire, so each one gets a real source.
	static readonly Dictionary<string, CircuitConnectProbe> sources = new();

	static void Drive( CircuitCheck check, CircuitTestRig rig, CircuitComponent part, string input, string output, CircuitValue value )
	{
		var key = part.Id + " " + input;
		if ( !sources.TryGetValue( key, out var source ) )
		{
			source = sources[key] = CircuitConnectProbe.Make( rig );
			check.Equal( null, rig.Wire( source, output, part, input ), $"{part.CatalogId}: a wire goes into {input}" );
		}

		CircuitSystem.Step( 0 );
		source.Say( output, value );
		rig.Run( 3, 0.05f );
	}

	static void Amount( CircuitCheck check, CircuitTestRig rig, CircuitComponent part, string id, double value ) =>
		Drive( check, rig, part, id, "ONumber", CircuitValue.Of( value ) );

	static void Switch( CircuitCheck check, CircuitTestRig rig, CircuitComponent part, string id, bool on ) =>
		Drive( check, rig, part, id, "OBool", CircuitValue.Of( on ) );

	static bool Active( CircuitComponent part ) => CircuitTestRig.Bool( part, "Active" );

	static GameObject Box( CircuitTestRig rig, string name, Vector3 at, bool moving, float size = 30 )
	{
		var go = rig.Object( name, at );
		go.AddComponent<BoxCollider>().Scale = new Vector3( size );
		var body = go.AddComponent<Rigidbody>();
		body.Gravity = false;
		body.MotionEnabled = moving;
		return go;
	}

	// A part that pushes its own body.
	static CircuitComponent Loose( CircuitTestRig rig, string id, Vector3 at )
	{
		var part = rig.Spawn( id, at );
		part.GameObject.AddComponent<BoxCollider>().Scale = new Vector3( 12 );
		var body = part.GameObject.AddComponent<Rigidbody>();
		body.Gravity = false;
		return part;
	}

	static void Thruster( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var part = (CircuitVectorThruster)Loose( rig, "physics.vector_thruster", at );
		var button = Button( check, rig, part );
		Press( rig, button, true );
		check.True( Active( part ) && CircuitTestRig.Number( part, "Thrust" ) > 0, "one button makes a thruster push out of its nose" );
		var full = CircuitTestRig.Number( part, "Thrust" );
		Amount( check, rig, part, "Power", 0.5 );
		check.True( Math.Abs( CircuitTestRig.Number( part, "Thrust" ) - full / 2 ) <= 2, $"Power 0.5 halves the push: {CircuitTestRig.Number( part, "Thrust" )} of {full}" );
		Amount( check, rig, part, "Power", -1 );
		check.True( CircuitTestRig.Number( part, "Thrust" ) < 0, "a negative Power pushes backwards" );
		Switch( check, rig, part, "Reverse", true );
		check.True( CircuitTestRig.Number( part, "Thrust" ) > 0, "Reverse turns it round" );
		Press( rig, button, false );
		check.True( !Active( part ) && part.LastForce.IsNearZeroLength, "off stops the thruster" );

		part.ToggleOn = true;
		Press( rig, button, true );
		Press( rig, button, false );
		check.True( Active( part ), "toggle: one press leaves it on" );
		Press( rig, button, true );
		Press( rig, button, false );
		check.True( !Active( part ), "toggle: the next press turns it off" );
	}

	static void Forcer( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var part = (CircuitForcer)rig.Spawn( "physics.forcer", at );
		Box( rig, "forcer target", at + part.WorldRotation.Forward * 60, true );
		var button = Button( check, rig, part );
		Press( rig, button, true );
		check.True( Active( part ) && part.Wanted() > 0, "one button makes a forcer push" );
		Amount( check, rig, part, "Strength", 500 );
		check.True( Active( part ), "a wired Strength keeps it pushing" );
		Switch( check, rig, part, "Reverse", true );
		check.True( part.Wanted() < 0, "Reverse pulls" );
		Press( rig, button, false );
		check.True( !Active( part ) && part.LastForce.IsNearZeroLength, "off stops the forcer" );
	}

	static void Hoverball( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var part = (CircuitHoverball)Loose( rig, "physics.hoverball", at );
		var button = Button( check, rig, part );
		Press( rig, button, true );
		check.True( Active( part ), "one button makes a hoverball hold" );
		var held = part.Target;
		Amount( check, rig, part, "Speed", 100 );
		Switch( check, rig, part, "Up", true );
		rig.Run( 7, 0.05f );
		check.True( part.Target > held + 20, $"Speed moves the height it holds: {held} to {part.Target}" );
		Switch( check, rig, part, "Up", false );
		Press( rig, button, false );
		check.True( !Active( part ) && part.LastForce.IsNearZeroLength, "off lets go" );
	}

	static void Weight( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var part = Loose( rig, "physics.weight", at );
		var button = Button( check, rig, part );
		Press( rig, button, true );
		check.True( Active( part ), "one button switches the weight on" );
		Amount( check, rig, part, "Mass", 500 );
		check.Near( 500, (float)CircuitTestRig.Number( part, "Mass" ), 1, "the number is its mass" );
		Press( rig, button, false );
		check.True( !Active( part ) && CircuitTestRig.Number( part, "Mass" ) != 500, "off gives the old mass back" );
	}

	static void Magnet( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var part = Loose( rig, "physics.magnet", at );
		Ownable.Set( part.GameObject, Connection.Local );
		var button = Button( check, rig, part );
		Press( rig, button, true );
		check.True( Active( part ), "one button switches the magnet on" );
		Amount( check, rig, part, "Strength", 4000 );
		check.True( Active( part ), "a wired Strength keeps it on" );
		Press( rig, button, false );
		check.True( !Active( part ) && !CircuitTestRig.Bool( part, "Holding" ), "off lets go" );
	}

	static void Latch( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var part = Loose( rig, "physics.latch", at );
		Box( rig, "latch target", at + part.WorldRotation.Forward * 25, false );
		var button = Button( check, rig, part );
		Press( rig, button, true );
		check.True( Active( part ), "one button makes a latch grab what is in front" );
		Press( rig, button, false );
		check.True( !Active( part ), "off lets go of it" );
	}

	static void Servo( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var control = (CircuitServo)rig.Spawn( "physics.servo", at );
		var stand = Box( rig, "hinge base", at + Vector3.Up * 40, false );
		var arm = Box( rig, "hinge arm", at + Vector3.Up * 40 + Vector3.Left * 40, true );
		var pin = new GameObject( stand, true, "hinge end" );
		var joint = arm.AddComponent<HingeJoint>();
		joint.Body = pin;
		joint.Motor = HingeJoint.MotorMode.Disabled;
		check.True( control.Toggle( joint ), "servo takes a hinge" );
		var button = Button( check, rig, control );
		Press( rig, button, true );
		check.True( Active( control ), "one button runs the servo" );
		Amount( check, rig, control, "Speed", 180 );
		check.True( Active( control ), "a wired Speed keeps it running" );
		Press( rig, button, false );
		check.True( !Active( control ), "off stops the servo" );
	}

	static void Hydraulic( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var control = (CircuitHydraulicController)rig.Spawn( "physics.hydraulic", at );
		var stand = Box( rig, "ram base", at + Vector3.Up * 40, false );
		var load = Box( rig, "ram load", at + Vector3.Up * 40 + Vector3.Forward * 40, true );
		var pin = new GameObject( stand, true, "ram pin" );
		var tip = new GameObject( load, true, "ram end" );
		var joint = pin.AddComponent<SliderJoint>();
		joint.Body = tip;
		var item = pin.AddComponent<LengthConstraintEntity>();
		item.Joint = joint;
		item.MinLength = 10;
		item.MaxLength = 50;
		item.Length = 0;
		item.Animated = false;
		check.True( control.Toggle( item ), "controller takes a slider" );
		var button = Button( check, rig, control );
		Amount( check, rig, control, "Speed", 1000 );
		Press( rig, button, true );
		check.True( Active( control ) && item.Length > 0, "one button extends the ram" );
		var extended = item.Length;
		Press( rig, button, false );
		check.True( !Active( control ), "off reports idle" );
		rig.Run( 20, 0.05f );
		check.True( item.Length < extended, "and the ram goes back" );
	}

	static void Wheel( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var chassis = Box( rig, "wheel chassis", at, true, 60 );
		Ownable.Set( chassis, Connection.Local );
		CircuitLimits.Reset();
		var result = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "physics.wheel",
			Surface = new Transform( at + Vector3.Left * 32, Rotation.LookAt( Vector3.Left, Vector3.Up ) ), WeldTo = chassis } );
		check.True( result.Ok, "a wheel spawns on a chassis: " + result.Reason );
		if ( !result.Ok ) return;
		rig.Keep( result.Object );
		Ownable.Set( result.Object, Connection.Local );
		result.Object.Enabled = true;
		var part = result.Object.GetComponent<CircuitWheel>();
		check.True( part.Mount(), "and mounts" );
		var button = Button( check, rig, part );
		Press( rig, button, true );
		check.True( Active( part ) && part.Drive() > 0, "one button drives the wheel" );
		Amount( check, rig, part, "TopSpeed", 100 );
		check.True( Active( part ), "a wired TopSpeed keeps it driving" );
		Switch( check, rig, part, "Reverse", true );
		check.True( part.Drive() < 0, "Reverse drives backwards" );
		Press( rig, button, false );
		check.True( !Active( part ) && part.Drive() == 0, "off stops the wheel" );
	}
}
