/// <summary>
/// The physics parts' everyday controls (item 103): On, Power and Reverse on real wires, the toggle
/// setting, the Force Beam's and Magnet's Filter, the Magnet's release and throw, and Prop Control
/// putting a prop back.
/// </summary>
public static class CircuitBasicControlTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Switch( check );
			Thruster( check, rig );
			Forcer( check, rig );
			Weight( check, rig );
			Wheel( check, rig );
			Magnet( check, rig );
			PropControl( check, rig );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	// A constant wired into an input, and a way to change what it sends.
	static CircuitConstant Source( CircuitCheck check, CircuitTestRig rig, CircuitComponent target, string input, float value )
	{
		var source = (CircuitConstant)rig.Spawn( "input.constant", target.WorldPosition + Vector3.Up * 200 );
		Send( rig, source, value );
		check.True( rig.Wire( source, "Out", target, input ) is null, "wired " + input );
		rig.Run( 2, 0.02f );
		return source;
	}

	static void Send( CircuitTestRig rig, CircuitConstant source, float value )
	{
		source.Value = value;
		rig.Run( 3, 0.02f );
	}

	static Rigidbody Body( GameObject go )
	{
		go.AddComponent<BoxCollider>().Scale = new Vector3( 32 );
		var body = go.AddComponent<Rigidbody>();
		body.Gravity = false;
		body.MassOverride = 10;
		return body;
	}

	static void Switch( CircuitCheck check )
	{
		var held = new CircuitSwitch();
		check.True( held.Read( true, false ) && !held.Read( false, false ), "held: on only while pressed" );
		var toggled = new CircuitSwitch();
		check.True( toggled.Read( true, true ) && toggled.Read( false, true ), "toggle: a press stays on" );
		check.True( !toggled.Read( true, true ) && !toggled.Read( false, true ), "toggle: the next press is off" );
	}

	static void Thruster( CircuitCheck check, CircuitTestRig rig )
	{
		var thruster = (CircuitVectorThruster)rig.Spawn( "physics.vector_thruster", new Vector3( -2000, -3000, 2000 ) );
		var body = Body( thruster.GameObject );
		thruster.Push();
		check.True( thruster.LastForce == Vector3.Zero, "unwired with Thrust 0 it pushes nothing, as before" );

		var on = Source( check, rig, thruster, "On", 1 );
		thruster.Push();
		var full = CircuitPhysics.Cap( thruster.WorldRotation.Forward * CircuitVectorThruster.DefaultThrust ) * body.Mass;
		check.Near( full, thruster.LastForce, 1f, "On alone pushes out of its nose" );
		check.True( CircuitTestRig.Bool( thruster, "Active" ), "and says so" );

		var power = Source( check, rig, thruster, "Power", 0.5f );
		thruster.Push();
		check.Near( full * 0.5f, thruster.LastForce, 1f, "Power 0.5 is half" );
		var reverse = Source( check, rig, thruster, "Reverse", 1 );
		thruster.Push();
		check.Near( full * -0.5f, thruster.LastForce, 1f, "Reverse pushes backwards" );
		Send( rig, reverse, 0 );
		Send( rig, power, -0.5f );
		thruster.Push();
		check.Near( full * -0.5f, thruster.LastForce, 1f, "so does negative Power" );

		Send( rig, on, 0 );
		thruster.Push();
		check.True( thruster.LastForce == Vector3.Zero && !CircuitTestRig.Bool( thruster, "Active" ), "off stops it" );

		thruster.ToggleOn = true;
		Send( rig, on, 1 );
		Send( rig, on, 0 );
		thruster.Push();
		check.True( thruster.LastForce != Vector3.Zero, "in toggle mode one press keeps it flying" );
	}

	static void Forcer( CircuitCheck check, CircuitTestRig rig )
	{
		var forcer = (CircuitForcer)rig.Spawn( "physics.forcer", new Vector3( -2000, 3000, 2000 ) );
		check.True( forcer.Wanted() == 0, "unwired it is off, as before" );
		var on = Source( check, rig, forcer, "On", 1 );
		check.Equal( 1.0, forcer.Wanted(), "On alone is a Force of 1" );
		Source( check, rig, forcer, "Reverse", 1 );
		check.Equal( -1.0, forcer.Wanted(), "Reverse pulls" );
		Send( rig, on, 0 );
		check.Equal( 0.0, forcer.Wanted(), "off stops it" );
	}

	static void Weight( CircuitCheck check, CircuitTestRig rig )
	{
		var weight = (CircuitWeight)rig.Spawn( "physics.weight", new Vector3( 2000, 3000, 2000 ) );
		weight.BaseMass = 200;
		check.Near( 200f, weight.Wanted(), 0.01f, "unwired it weighs its Mass" );
		var on = Source( check, rig, weight, "On", 0 );
		check.Near( CircuitHost.Limits().MinMass, weight.Wanted(), 0.01f, "switched off it weighs the least allowed" );
		Send( rig, on, 1 );
		check.Near( 200f, weight.Wanted(), 0.01f, "and its Mass again when on" );
	}

	static void Wheel( CircuitCheck check, CircuitTestRig rig )
	{
		var wheel = (CircuitWheel)rig.Spawn( "physics.wheel", new Vector3( 2000, -3000, 2000 ) );
		check.Near( 0f, wheel.Drive(), 0.001f, "unwired it does not drive" );
		var on = Source( check, rig, wheel, "On", 1 );
		check.Near( 1f, wheel.Drive(), 0.001f, "On alone is full throttle" );
		Source( check, rig, wheel, "Reverse", 1 );
		check.Near( -1f, wheel.Drive(), 0.001f, "Reverse drives back" );
		Send( rig, on, 0 );
		check.Near( 0f, wheel.Drive(), 0.001f, "off stops driving" );
	}

	static void Magnet( CircuitCheck check, CircuitTestRig rig )
	{
		var at = new Vector3( 2000, 0, 3200 );
		var magnet = (CircuitMagnet)rig.Spawn( "physics.magnet", at );
		Ownable.Set( magnet.GameObject, Connection.Local );
		var box = rig.Object( "magnet_load", at + magnet.WorldRotation.Forward * 40 );
		var body = Body( box );

		rig.Feed( magnet, "On", true );
		magnet.RunThink( 0.02f );
		check.True( magnet.Holds( body ), "picks the box up" );

		var release = Source( check, rig, magnet, "Release", 1 );
		magnet.RunThink( 0.02f );
		check.True( !magnet.Holds( body ) && !magnet.Powered, "Release drops it" );
		Send( rig, release, 0 );
		rig.Feed( magnet, "On", true );
		rig.Run( 10, 0.05f );
		magnet.RunThink( 0.02f );
		if ( magnet.Holds( body ) )
		{
			rig.Feed( magnet, "Throw", true );
			magnet.RunThink( 0.02f );
			check.True( !magnet.Holds( body ) && Vector3.Dot( body.Velocity, magnet.WorldRotation.Forward ) > 100, "Throw sends it off" );
			rig.Feed( magnet, "Throw", false );
		}

		// A wired filter that brings nothing lets nothing through.
		var filter = rig.Spawn( "gate.latch", at + Vector3.Up * 300 );
		check.True( rig.Wire( filter, "Out", magnet, "Filter" ) is null, "wired Filter" );
		box.WorldPosition = at + magnet.WorldRotation.Forward * 40;
		rig.Run( 10, 0.05f );
		magnet.RunThink( 0.02f );
		check.True( !magnet.Holds( body ), "a Filter with no filter behind it holds nothing" );
		filter.GameObject.DestroyImmediate();
	}

	static void PropControl( CircuitCheck check, CircuitTestRig rig )
	{
		var at = new Vector3( 0, -3000, 2000 );
		var holder = rig.Object( "prop_control", at );
		var control = holder.AddComponent<CircuitPropControl>();
		Ownable.Set( holder, Connection.Local );

		var prop = rig.Object( "controlled", at + Vector3.Forward * 60 );
		var renderer = prop.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load( "models/dev/box.vmdl" );
		renderer.Tint = Color.Green;
		var collider = prop.AddComponent<BoxCollider>();
		Ownable.Set( prop, Connection.Local );
		holder.AddComponent<FixedJoint>().Body = prop;

		control.Decide();
		check.True( !control.Shown.IsValid() && renderer.Tint == Color.Green, "with nothing asked it leaves the prop alone" );

		control.Colour = Color.Red;
		control.Solid = false;
		control.Decide();
		check.True( control.Shown == prop && renderer.Tint == Color.Red, "paints the welded prop" );
		check.True( collider.Tags.Has( "noclip" ), "and lets things through it" );

		control.Visible = false;
		control.Decide();
		check.Near( 0f, renderer.Tint.a, 0.001f, "hidden" );

		control.Enabled = false;
		check.True( renderer.Tint == Color.Green && !collider.Tags.Has( "noclip" ), "removed, the prop is as it was" );
	}
}
