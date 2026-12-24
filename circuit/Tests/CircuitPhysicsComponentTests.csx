/// <summary>
/// The physics components' host logic: forcer and vector thruster pushes and the policy's
/// acceleration cap, the hoverball's height hold, the hydraulic controller, the weight's mass
/// limits, and the weld latch's joins.
/// </summary>
public static class CircuitPhysicsComponentTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Forcer( check, rig );
			VectorThruster( check, rig );
			Hoverball( check, rig );
			Hydraulic( check, rig );
			Weight( check, rig );
			Latch( check, rig );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	/// <summary>
	/// Gives <paramref name="go"/> a 32-unit collider and a 10 kg body that gravity doesn't move.
	/// </summary>
	static Rigidbody Body( GameObject go )
	{
		go.AddComponent<BoxCollider>().Scale = new Vector3( 32 );
		var body = go.AddComponent<Rigidbody>();
		body.Gravity = false;
		body.MassOverride = 10;
		return body;
	}

	static void Forcer( CircuitCheck check, CircuitTestRig rig )
	{
		var origin = new Vector3( -3000, 3000, 2000 );
		var forcer = (CircuitForcer)rig.Spawn( "physics.forcer", origin );
		var box = rig.Object( "circuit_test_box", origin + new Vector3( 66, 0, 0 ) );
		var body = Body( box );

		forcer.Strength = 1;
		forcer.Length = 20;
		rig.Feed( forcer, "Force", 100.0 );
		forcer.Push();
		check.True( !CircuitTestRig.Bool( forcer, "Hit" ) && forcer.LastForce == Vector3.Zero, "nothing in reach, no push" );

		forcer.Length = 100;
		forcer.Push();
		check.True( CircuitTestRig.Bool( forcer, "Hit" ) && forcer.LastTarget == box, "the box is in reach" );
		check.Near( new Vector3( 100 * body.Mass, 0, 0 ), forcer.LastForce, 0.5f, "pushed along the beam by Force × mass" );

		rig.Feed( forcer, "Force", -1e12 );
		forcer.Push();
		var max = CircuitHost.Limits().MaxAcceleration;
		check.Near( -max * body.Mass, forcer.LastForce.x, 1f, "negative pulls, capped at MaxAcceleration" );

		rig.Feed( forcer, "Force", double.NaN );
		forcer.Push();
		check.True( forcer.LastForce == Vector3.Zero, "a non-finite force pushes nothing" );

		// Only what its owner has access to.
		rig.Feed( forcer, "Force", 100.0 );
		Ownable.Set( box, Connection.Local );
		forcer.Push();
		check.True( forcer.LastForce == Vector3.Zero && !CircuitTestRig.Bool( forcer, "Hit" ), "an owned prop isn't pushed by a forcer nobody owns" );
		var me = Player.FindLocalPlayer();
		check.True( me.IsValid(), "the harness has a local player to test against" );
		check.True( me.IsValid() && !CircuitPhysics.MayTouch( forcer, me.GameObject ), "nor is a player" );
		Ownable.Set( forcer.GameObject, Connection.Local );
		forcer.Push();
		check.True( forcer.LastTarget == box && forcer.LastForce != Vector3.Zero, "but is by its owner's forcer" );
		check.True( !CircuitPhysics.MayTouch( null, box ), "nothing touches without a component" );
	}

	static void VectorThruster( CircuitCheck check, CircuitTestRig rig )
	{
		var thruster = (CircuitVectorThruster)rig.Spawn( "physics.vector_thruster", new Vector3( -3000, -3000, 2000 ) );
		var body = Body( thruster.GameObject );
		thruster.WorldRotation = new Angles( 0, 90, 0 ).ToRotation();

		rig.Feed( thruster, "Force", new Vector3( 50, 0, 0 ) );
		check.Equal( 1.0, thruster.Scale, "an unwired multiplier counts as 1" );
		thruster.Push();
		check.Near( new Vector3( 0, 50 * body.Mass, 0 ), thruster.LastForce, 0.5f, "Force is in its own directions" );

		thruster.Relative = false;
		thruster.Multiplier = 2;
		thruster.Push();
		check.Near( new Vector3( 100 * body.Mass, 0, 0 ), thruster.LastForce, 0.5f, "or the world's, times Multiplier" );

		var limits = CircuitHost.Limits();
		var max = limits.MaxAcceleration;
		try
		{
			limits.MaxAcceleration = 10;
			thruster.Push();
			check.Near( 10 * body.Mass, thruster.LastForce.Length, 0.1f, "capped by the policy" );
		}
		finally
		{
			limits.MaxAcceleration = max;
		}

		thruster.Multiplier = 0;
		thruster.Push();
		check.True( thruster.LastForce == Vector3.Zero, "a wired 0 multiplier stops it" );
	}

	static void Hoverball( CircuitCheck check, CircuitTestRig rig )
	{
		var hover = (CircuitHoverball)rig.Spawn( "physics.hoverball", new Vector3( 3000, -3000, 2000 ) );
		var body = Body( hover.GameObject );

		rig.Run( 1, 0.1f );
		check.True( hover.LastForce == Vector3.Zero, "off: no push" );

		rig.Feed( hover, "On", true );
		check.Near( 2000f, (float)hover.Target, 0.1f, "On holds the current height" );
		rig.Feed( hover, "ZVelocity", 100.0 );
		rig.Run( 1, 0.5f );
		check.Near( 2050f, (float)hover.Target, 0.1f, "ZVelocity moves the target" );
		check.Near( 2050f, (float)CircuitTestRig.Number( hover, "TargetZ" ), 0.1f, "TargetZ shows it" );
		check.True( hover.LastForce.z > 0, "and it pushes up towards it" );

		rig.Feed( hover, "ZVelocity", 1e9 );
		rig.Run( 1, 1f );
		check.Near( 2050f + CircuitHost.Limits().MaxHoverSpeed, (float)hover.Target, 0.5f, "climbing is capped at MaxHoverSpeed" );
		check.True( hover.LastForce.Length <= CircuitHost.Limits().MaxAcceleration * body.Mass + 0.5f, "and pushing at MaxAcceleration" );

		rig.Feed( hover, "On", false );
		rig.Run( 1, 0.1f );
		check.True( hover.LastForce == Vector3.Zero, "off again: no push" );
		hover.Strength = 1000;
		check.Equal( 20f, hover.Strength, "strength is clamped" );
	}

	static void Hydraulic( CircuitCheck check, CircuitTestRig rig )
	{
		var controller = (CircuitHydraulicController)rig.Spawn( "physics.hydraulic" );
		var holder = new GameObject( controller.GameObject, true, "circuit_test_hydraulic" );
		var hydraulic = holder.AddComponent<LengthConstraintEntity>( false );
		hydraulic.MinLength = 10;
		hydraulic.MaxLength = 110;
		hydraulic.Length = 0.25f;

		controller.RunEvaluate();
		check.Equal( 1.0, CircuitTestRig.Number( controller, "Count" ), "it finds the hydraulic on its object" );
		check.Equal( 0.25f, hydraulic.Length, "it doesn't drive until Length is wired" );

		// A new tick before each change, as rig.Feed does: evaluations between steps share MaxWorkMsPerTick.
		CircuitSystem.Step( 0 );
		controller.Length = 60;
		check.Near( 0.5f, hydraulic.Length, 0.001f, "60 units is halfway from 10 to 110" );
		CircuitSystem.Step( 0 );
		controller.Length = 1000;
		check.Equal( 1f, hydraulic.Length, "clamped to its maximum" );
		CircuitSystem.Step( 0 );
		controller.Length = float.NaN;
		check.Equal( 0f, hydraulic.Length, "a non-finite length is its minimum" );

		hydraulic.MaxLength = hydraulic.MinLength;
		check.Equal( 0f, CircuitHydraulicController.Fraction( hydraulic, 50 ), "an empty span is 0" );
	}

	static void Weight( CircuitCheck check, CircuitTestRig rig )
	{
		var weight = (CircuitWeight)rig.Spawn( "physics.weight", new Vector3( 0, -3000, 2000 ) );
		var body = Body( weight.GameObject );

		CircuitSystem.Step( 0 );
		weight.BaseMass = 200;
		check.Equal( 200f, body.MassOverride, "it sets its mass from the setting" );
		rig.Feed( weight, "Mass", 75.0 );
		check.Equal( 75f, body.MassOverride, "the Mass input wins" );
		check.Equal( 75.0, CircuitTestRig.Number( weight, "Mass" ), "and shows" );

		var limits = CircuitHost.Limits();
		var max = limits.MaxMass;
		try
		{
			limits.MaxMass = 100;
			rig.Feed( weight, "Mass", 5000.0 );
			check.Equal( 100f, body.MassOverride, "within the policy's MaxMass" );
		}
		finally
		{
			limits.MaxMass = max;
		}

		rig.Feed( weight, "Mass", double.PositiveInfinity );
		check.Equal( 200f, body.MassOverride, "a non-finite mass falls back to the setting" );
	}

	static void Latch( CircuitCheck check, CircuitTestRig rig )
	{
		var origin = new Vector3( 0, 0, 3000 );
		var latch = (CircuitWeldLatch)rig.Spawn( "physics.latch", origin );
		var box = rig.Object( "circuit_test_box", origin + new Vector3( 26, 0, 0 ) );
		Body( box );

		latch.Range = 5;
		rig.Feed( latch, "Weld", true );
		check.True( !latch.WeldJoint.IsValid() && !CircuitTestRig.Bool( latch, "Welded" ), "nothing in reach, nothing welded" );

		latch.Range = 32;
		// A join can land a tick late (the work budget is wall-clock time), and the latch tries again every tick.
		for ( var i = 0; i < 5 && !latch.WeldJoint.IsValid(); i++ ) rig.Run( 1, 0.1f );
		check.True( latch.WeldJoint.IsValid() && CircuitTestRig.Bool( latch, "Welded" ), "it keeps trying and welds once something is in reach (within 5 ticks)" );
		if ( latch.WeldJoint.IsValid() )
		{
			check.True( latch.WeldJoint.Components.Get<FixedJoint>()?.Body == box, "to the box" );
			check.True( latch.WeldJoint.Flags.HasFlag( GameObjectFlags.NotSaved ), "the join isn't saved" );
		}
		check.True( latch.Output( "Target" ).Entity == box, "Target is the box" );

		rig.Feed( latch, "NoCollide", true );
		for ( var i = 0; i < 5 && !latch.FilterJoint.IsValid(); i++ ) rig.Run( 1, 0.1f );
		check.True( latch.FilterJoint.IsValid() && latch.FilterJoint.Components.Get<PhysicsFilter>()?.Body == box, "NoCollide adds a no-collide" );

		rig.Feed( latch, "Weld", false );
		check.True( latch.WeldJoint is null && !CircuitTestRig.Bool( latch, "Welded" ), "Weld off lets go" );
		check.True( CircuitTestRig.Bool( latch, "NoCollided" ), "the no-collide stays" );
		rig.Feed( latch, "NoCollide", false );
		check.True( latch.FilterJoint is null && latch.Output( "Target" ).Entity is null, "and goes with NoCollide" );

		latch.Range = 99999;
		check.Equal( CircuitWeldLatch.MaxReach, latch.Range, "range is clamped" );

		latch.Range = 32;
		Ownable.Set( box, Connection.Local );
		check.True( latch.Find() is null && !CircuitPhysics.MayJoin( latch, box ), "an owned prop isn't joined by a latch nobody owns" );
		Ownable.Set( latch.GameObject, Connection.Local );
		check.True( latch.Find() == box && CircuitPhysics.MayJoin( latch, box ), "but is by its owner's latch" );
	}
}
