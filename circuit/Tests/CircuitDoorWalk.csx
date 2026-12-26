/// <summary>
/// What a player can do at a door: a simulated body in the player group is pushed at it over a few physics
/// steps. A trace can't say, on every engine a "noclip" shape is hit by traces that a body passes.
/// </summary>
public static class CircuitDoorWalk
{
	const float Reach = 48f;
	const float Step = 1f / 50f;

	/// <summary>The walker comes out well past the door's middle.</summary>
	public static bool Through( GameObject door, Vector3 centre, Vector3 direction ) =>
		Walk( door, centre, direction, false ) > Reach * 0.5f;

	/// <summary>The walker gets to the door and never past its middle. One that never moved proves nothing.
	/// A thin door throws the walker back, so this goes by the furthest it got, not by where it ends.</summary>
	public static bool Stopped( GameObject door, Vector3 centre, Vector3 direction )
	{
		var along = Walk( door, centre, direction, true );
		return along < 0 && along > -Reach + 8;
	}

	// How far past the centre the walker ends, or got at its furthest, along the direction it is pushed.
	static float Walk( GameObject door, Vector3 centre, Vector3 direction, bool furthest )
	{
		direction = direction.Normal;
		// Stepping the physics moves the whole scene. Every other body stands still for the walk, so no door is
		// pushed away and nothing near it falls into or out of the way.
		var held = door.Scene.GetAllComponents<Rigidbody>().Where( x => x.MotionEnabled ).ToList();
		// An open door's native body is already held; give it back as it was found.
		var native = held.Select( x => x.PhysicsBody?.MotionEnabled ?? true ).ToList();
		foreach ( var frozen in held ) frozen.MotionEnabled = false;

		var walker = new GameObject( false, "circuit_test_walker" );
		walker.Tags.Add( "player" );
		walker.WorldPosition = centre - direction * Reach;
		walker.AddComponent<SphereCollider>().Radius = 4;
		var body = walker.AddComponent<Rigidbody>();
		body.Gravity = false;
		walker.Enabled = true;
		try
		{
			body.Velocity = direction * (Reach * 4);
			var along = -Reach;
			var most = -Reach;
			for ( var i = 0; i < 40 && along <= Reach * 0.5f; i++ )
			{
				walker.Scene.PhysicsWorld.Step( Step, 4 );
				along = (body.PhysicsBody.Position - centre).Dot( direction );
				most = MathF.Max( most, along );
			}
			return furthest ? most : along;
		}
		finally
		{
			walker.DestroyImmediate();
			for ( var i = 0; i < held.Count; i++ )
			{
				held[i].MotionEnabled = true;
				if ( !native[i] && held[i].PhysicsBody is { } body2 ) body2.MotionEnabled = false;
			}
		}
	}
}
