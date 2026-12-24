/// <summary>
/// The Force Beam on real physics: placed by the spawner, driven by a pressed button through a real
/// wire, then the physics world is stepped and the props in front of it are watched moving.
/// </summary>
public static class CircuitForcerPlayTests
{
	const float Step = 1f / 50f;

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var stage = "floor";
		try
		{
			var origin = new Vector3( -3000, -3000, 2500 );
			var floor = rig.Object( "circuit_test_floor", origin + new Vector3( 0, 0, -10 ) );
			floor.AddComponent<BoxCollider>().Scale = new Vector3( 4000, 4000, 20 );

			// A prop of the player's own and one nobody owns (a map entity), resting long enough to sleep.
			var prop = Box( rig, "circuit_test_prop", origin + new Vector3( 100, 0, 20 ) );
			Ownable.Set( prop, Connection.Local );
			var entity = Box( rig, "circuit_test_entity", origin + new Vector3( 100, 500, 20 ) );
			stage = "place";
			var beam = Place( check, rig, origin + new Vector3( 0, 0, 20 ) );
			var other = Place( check, rig, origin + new Vector3( 0, 500, 20 ) );
			if ( beam is null || other is null ) return check.Result();

			stage = "button";
			var player = Player.FindForConnection( Connection.Local );
			var button = (CircuitButton)rig.Spawn( "input.button", player.EyeTransform.Position + player.EyeTransform.Rotation.Forward * 30 );
			foreach ( var forcer in new[] { beam, other } )
				check.True( rig.Wire( button, "Out", forcer, "Force" ) is null, "the button wires into Force" );

			stage = "settle";
			Simulate( rig, 3f );
			var start = prop.GetComponent<Rigidbody>().PhysicsBody.Position;
			var entityStart = entity.GetComponent<Rigidbody>().PhysicsBody.Position;

			stage = "press";
			button.PressFrom( Connection.Local, true );
			check.True( button.IsOn, "the player presses the button" );
			Simulate( rig, 1f );
			var moved = prop.GetComponent<Rigidbody>().PhysicsBody.Position - start;
			var entityMoved = entity.GetComponent<Rigidbody>().PhysicsBody.Position - entityStart;
			check.True( moved.x > 50, $"a button on Force pushes the owner's prop away, moved {moved.x:0.0} in 1 s (force {beam.LastForce}, hit {CircuitTestRig.Bool( beam, "Hit" )}, in {beam.Force})" );
			check.True( entityMoved.x > 50, $"and an unowned entity, moved {entityMoved.x:0.0} in 1 s (force {other.LastForce})" );

			button.PressFrom( Connection.Local, false );
		}
		catch ( System.Exception e ) { check.True( false, $"threw at {stage}: {e}" ); }
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static GameObject Box( CircuitTestRig rig, string name, Vector3 at )
	{
		var go = rig.Object( name, at );
		go.AddComponent<BoxCollider>().Scale = 40;
		go.AddComponent<Rigidbody>().MassOverride = 100;
		return go;
	}

	static CircuitForcer Place( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = "physics.forcer", Label = "", TvScale = 1,
			Surface = new Transform( at, Rotation.LookAt( Vector3.Forward, Vector3.Up ) )
		} );
		check.True( result.Ok, $"a force beam places: {result.Reason}" );
		if ( !result.Ok ) return null;
		rig.Keep( result.Object );
		// As the placing tool does after a spawn.
		Ownable.Set( result.Object, Connection.Local );
		result.Object.Enabled = true;
		var forcer = result.Object.GetComponent<CircuitForcer>();
		forcer.Length = 2000;
		// Held in place, as a frozen part is.
		var body = result.Object.GetComponent<Rigidbody>();
		if ( body.IsValid() ) body.MotionEnabled = false;
		return forcer;
	}

	static void Simulate( CircuitTestRig rig, float seconds )
	{
		var scene = Game.ActiveScene;
		for ( var i = 0; i < (int)(seconds / Step); i++ )
		{
			rig.Run( 1, Step );
			scene.PhysicsWorld.Step( Step, 4 );
		}
	}
}
