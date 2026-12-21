/// <summary>Host-side regression cases for sustained power, policy and target changes.</summary>
public static class CircuitPhysicsHoldTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var range = limits.MaxRange;
		var acceleration = limits.MaxAcceleration;
		var minimum = limits.MinMass;
		var maximum = limits.MaxMass;
		try
		{
			var at = new Vector3( -3500, 900, 4200 );
			var beam = (CircuitForcer)rig.Spawn( "physics.forcer", at );
			var box = rig.Object( "beam target", at + Vector3.Forward * 50 );
			Body( box );
			limits.MaxRange = 20;
			rig.Feed( beam, "Length", 900.0 );
			rig.Feed( beam, "Force", 20.0 );
			beam.Push();
			check.True( beam.Reach == 20 && !beam.Output( "Hit" ).IsOn, "host caps wired beam" );
			limits.MaxRange = range;
			beam.Push();
			check.True( beam.LastTarget == box && beam.LastForce.x > 0, "positive beam contact" );
			rig.Feed( beam, "Force", 0.0 );
			beam.Push();
			check.True( beam.LastTarget is null && beam.LastForce == Vector3.Zero && !beam.Output( "Hit" ).IsOn, "zero clears direct push" );

			at += Vector3.Up * 200;
			var load = rig.Object( "attached load", at );
			var body = Body( load );
			var jet = (CircuitVectorThruster)rig.Spawn( "physics.vector_thruster", at );
			jet.GameObject.AddComponent<FixedJoint>( false ).Body = load;
			jet.WorldRotation = new Angles( 0, 90, 0 ).ToRotation();
			limits.MaxAcceleration = 12;
			jet.Multiplier = -2;
			rig.Feed( jet, "Force", Vector3.Forward * 30 );
			jet.RunThink( 0.02f );
			check.Near( new Vector3( 0, -12, 0 ) * body.Mass, jet.LastForce, 0.1f, "rotated local reversed and capped" );
			jet.Relative = false;
			jet.RunThink( 0.02f );
			check.Near( Vector3.Forward * (-12 * body.Mass), jet.LastForce, 0.1f, "world axis while held" );
			limits.MaxAcceleration = acceleration;

			var hover = (CircuitHoverball)rig.Spawn( "physics.hoverball", at );
			hover.GameObject.AddComponent<FixedJoint>( false ).Body = load;
			rig.Feed( hover, "On", true );
			load.WorldPosition = at - Vector3.Up * 5;
			hover.RunThink( 0.1f );
			check.True( hover.LastForce.z > 0 && hover.Output( "TargetZ" ).Number == at.z && hover.Output( "Z" ).Number == at.z - 5, "load below captured height" );
			Ownable.Set( load, Connection.Local );
			jet.RunThink( 0.02f );
			hover.RunThink( 0.1f );
			check.True( jet.LastForce == Vector3.Zero && hover.LastForce == Vector3.Zero, "attached forces stop on access loss" );
			Ownable.Set( hover.GameObject, Connection.Local );
			hover.RunThink( 0.1f );
			check.True( hover.Target == at.z - 5 && hover.LastForce.z > 0, "fresh capture when access returns" );
			rig.Feed( hover, "On", false );
			load.WorldPosition = at - Vector3.Up * 10;
			hover.RunThink( 0.1f );
			check.True( hover.LastForce == Vector3.Zero && hover.Output( "Z" ).Number == at.z - 10 && hover.Target == at.z - 5, "off tracks actual height without moving target" );

			var weight = (CircuitWeight)rig.Spawn( "physics.weight", at + Vector3.Up * 200 );
			var self = Body( weight.GameObject );
			weight.GameObject.AddComponent<FixedJoint>( false ).Body = load;
			limits.MinMass = 3;
			limits.MaxMass = 25;
			weight.BaseMass = 75;
			rig.Feed( weight, "Mass", 0.5 );
			check.Equal( 3f, self.MassOverride, "positive mass floor" );
			rig.Feed( weight, "Mass", 0.0 );
			check.Equal( 25f, self.MassOverride, "zero uses capped configured mass" );
			rig.Feed( weight, "Mass", 1e80 );
			check.True( self.MassOverride <= 25 && body.MassOverride == 10, "overflow fallback capped on own body only" );

			Latch( check, rig, at + Vector3.Up * 400 );
		}
		finally
		{
			limits.MaxRange = range;
			limits.MaxAcceleration = acceleration;
			limits.MinMass = minimum;
			limits.MaxMass = maximum;
			rig.Dispose();
		}
		return check.Result();
	}

	static Rigidbody Body( GameObject go )
	{
		go.AddComponent<BoxCollider>().Scale = new Vector3( 6 );
		var body = go.AddComponent<Rigidbody>();
		body.MassOverride = 10;
		return body;
	}

	static void Latch( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var latch = (CircuitWeldLatch)rig.Spawn( "physics.latch", at );
		var box = rig.Object( "latch target", at + Vector3.Forward * 24 );
		Body( box );
		rig.Feed( latch, "Weld", true );
		check.True( latch.WeldJoint.IsValid() && latch.WeldJoint.Components.Get<FixedJoint>().EnableCollision && !latch.Output( "NoCollided" ).IsOn, "weld alone permits collisions" );
		latch.WorldRotation = new Angles( 0, 90, 0 ).ToRotation();
		rig.Feed( latch, "NoCollide", true );
		check.True( latch.FilterJoint.IsValid() && latch.FilterJoint.Components.Get<PhysicsFilter>().Body == box, "same pair after aim changes" );
		rig.Feed( latch, "NoCollide", false );
		check.True( latch.Output( "Welded" ).IsOn && latch.FilterJoint is null, "release filter independently" );
		rig.Feed( latch, "NoCollide", true );
		Ownable.Set( box, Connection.Local );
		latch.RunThink( 0.1f );
		check.True( !latch.Output( "Welded" ).IsOn && !latch.Output( "NoCollided" ).IsOn && latch.Output( "Target" ).Entity is null, "held pair revoked" );
		Ownable.Set( latch.GameObject, Connection.Local );
		latch.WorldRotation = Rotation.Identity;
		CircuitSystem.Step( 0.1f );
		latch.RunThink( 0.1f );
		check.True( latch.Joined() == box, "held power reacquires authorized target" );
		box.DestroyImmediate();
		latch.RunThink( 0.1f );
		check.True( !latch.WeldJoint.IsValid() && !latch.FilterJoint.IsValid() && latch.Output( "Target" ).Entity is null, "target deletion releases both" );
	}
}
