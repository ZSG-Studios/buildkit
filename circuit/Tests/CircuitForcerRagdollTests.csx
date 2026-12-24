/// <summary>
/// The Force Beam against an entity made of several bodies: a resting citizen ragdoll, pushed by a
/// spawned, wired beam while the physics world is stepped.
/// </summary>
public static class CircuitForcerRagdollTests
{
	const float Step = 1f / 50f;

	public static string Run() => Run( 0 );

	/// <summary>The control for item 7: at the old push strength of 1 this must fail.</summary>
	public static string RunOldStrength() => Run( 1 );

	static string Run( float strength )
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			// The control gets its own spot: objects a run disposes of last until the frame ends.
			var origin = new Vector3( -3000, 3000 + strength * 1200, 2500 );
			var floor = rig.Object( "circuit_test_floor", origin + new Vector3( 0, 0, -10 ) );
			floor.AddComponent<BoxCollider>().Scale = new Vector3( 4000, 4000, 20 );

			var doll = rig.Object( "circuit_test_ragdoll", origin + new Vector3( 100, 0, 2 ) );
			var renderer = doll.AddComponent<SkinnedModelRenderer>();
			renderer.Model = Model.Load( "models/citizen/citizen.vmdl" );
			var physics = doll.AddComponent<ModelPhysics>();
			physics.Model = renderer.Model;
			physics.Renderer = renderer;
			var bodies = doll.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ).ToList();
			check.True( bodies.Count > 1, $"the ragdoll has bodies: {bodies.Count}" );
			if ( bodies.Count < 2 ) return check.Result();
			Simulate( rig, 3f );
			// Aim at the heaviest bone: the average of all bones can fall in a gap of a lying body.
			var torso = bodies.OrderByDescending( x => x.PhysicsBody.Mass ).First().PhysicsBody;
			var start = torso.MassCenter;

			var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = Connection.Local, Entry = "physics.forcer", Label = "", TvScale = 1,
				Surface = new Transform( start - Vector3.Forward * 100, Rotation.LookAt( Vector3.Forward, Vector3.Up ) )
			} );
			check.True( result.Ok, $"a force beam places: {result.Reason}" );
			if ( !result.Ok ) return check.Result();
			rig.Keep( result.Object );
			Ownable.Set( result.Object, Connection.Local );
			result.Object.Enabled = true;
			var forcer = result.Object.GetComponent<CircuitForcer>();
			forcer.Length = 400;
			if ( strength > 0 ) forcer.Strength = strength;
			var own = result.Object.GetComponent<Rigidbody>();
			if ( own.IsValid() ) own.MotionEnabled = false;

			var player = Player.FindForConnection( Connection.Local );
			var button = (CircuitButton)rig.Spawn( "input.button", player.EyeTransform.Position + player.EyeTransform.Rotation.Forward * 30 );
			check.True( rig.Wire( button, "Out", forcer, "Force" ) is null, "the button wires into Force" );
			var beam = CircuitPhysics.Beam( forcer, forcer.Reach );
			button.PressFrom( Connection.Local, true );
			// The ragdoll may still be rolling, so the beam is kept on its torso, and each tick's Hit is counted.
			start = torso.MassCenter;
			var hits = 0;
			var push = 0f;
			for ( var i = 0; i < 50; i++ )
			{
				result.Object.WorldPosition = torso.MassCenter - Vector3.Forward * 100;
				rig.Run( 1, Step );
				if ( CircuitTestRig.Bool( forcer, "Hit" ) && forcer.LastTarget.IsValid() )
				{
					hits++;
					// The acceleration given to the bone hit. Movement alone can come from the ragdoll settling.
					push = Math.Max( push, forcer.LastForce.Length / forcer.LastTarget.GetComponent<Rigidbody>().Mass );
				}
				Game.ActiveScene.PhysicsWorld.Step( Step, 4 );
			}
			var moved = torso.MassCenter - start;
			check.True( hits > 0 && push >= 500 && moved.x > 20, $"the beam pushes the ragdoll away, moved {moved.x:0.0} in 1 s (acceleration {push:0}, hit on {hits} of 50 ticks, in {forcer.Force}, first trace {beam.Hit} {beam.GameObject?.Name}, rigid {beam.GameObject?.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors ) is not null}, aimed at {start - origin})" );
			button.PressFrom( Connection.Local, false );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void Simulate( CircuitTestRig rig, float seconds )
	{
		for ( var i = 0; i < (int)(seconds / Step); i++ )
		{
			rig.Run( 1, Step );
			Game.ActiveScene.PhysicsWorld.Step( Step, 4 );
		}
	}
}
