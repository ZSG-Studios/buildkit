/// <summary>
/// A part placed on a prop is welded to it. The physgun's pickup lets go of a frozen support and
/// keeps one that can move.
/// </summary>
public static class CircuitPartMountTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var frozen = Place( rig, check, new Vector3( 6000, 0, 3000 ), false );
			var moving = Place( rig, check, new Vector3( 6000, 400, 3000 ), true );

			var at = frozen.WorldPosition;
			Pickup( frozen );
			Drop( frozen );
			check.True( frozen.GetComponent<FixedJoint>() is not null, "a click that moves nothing puts the weld back" );
			check.Near( at, frozen.WorldPosition, 0.1f, "and leaves it in place" );

			Pickup( frozen );
			check.True( frozen.GetComponent<FixedJoint>() is null, "picking up lets go of a frozen prop" );
			frozen.WorldPosition = at + Vector3.Up * 40;
			Drop( frozen );
			check.True( frozen.GetComponent<FixedJoint>() is null, "a moved part stays free" );
			Pickup( moving );
			check.True( moving.GetComponent<FixedJoint>() is not null, "a prop that can move keeps its part" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	// The events Sandbox's physgun sends to the held root.
	static void Pickup( GameObject part ) => part.RunEvent<IPhysgunEvent>( x => x.OnPhysgunPickup() );
	static void Drop( GameObject part ) => part.RunEvent<IPhysgunEvent>( x => x.OnPhysgunDrop() );

	static GameObject Place( CircuitTestRig rig, CircuitCheck check, Vector3 at, bool moving )
	{
		var wall = rig.Object( "circuit_mount_wall", at + Vector3.Forward * 4 );
		wall.AddComponent<BoxCollider>().Scale = new Vector3( 8, 120, 120 );
		var body = wall.AddComponent<Rigidbody>();
		body.Gravity = false;
		body.MotionEnabled = moving;
		Ownable.Set( wall, Connection.Local );

		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = "input.button", Surface = new Transform( at, Rotation.LookAt( -Vector3.Forward ) ), WeldTo = wall
		} );
		check.True( result.Ok, "button placed on a prop" );
		var part = rig.Keep( result.Object );
		part.Enabled = true;
		check.True( part.GetComponent<FixedJoint>() is not null, "it is welded to the prop" );
		return part;
	}
}
