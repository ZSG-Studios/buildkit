/// <summary>
/// Paste options: frozen or moving bodies, at the original position, and keeping or stripping
/// constraints while wires always stay.
/// </summary>
public static class BlueprintPasteOptionsTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 8 );
		try
		{
			var a = world.Prop( Vector3.Zero, "blueprint_opt_a" );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ), "blueprint_opt_b" );
			a.WorldRotation = Rotation.FromYaw( 15f );
			world.Weld( a, b );
			world.Link( a, b );
			check.Equal( null, world.Copy( a, 0f ).Reason, "the contraption copies" );

			// Frozen
			var frozen = PasteAndRun( world, new Vector3( 0f, 0f, 300f ), true, false, true );
			check.True( frozen.Count == 2 && frozen.All( x => x.GetComponent<Rigidbody>( true ) is { MotionEnabled: false } ), "a frozen paste stops every body" );

			// Not frozen
			var moving = PasteAndRun( world, new Vector3( 0f, 0f, 500f ), false, false, true );
			check.True( moving.Count == 2 && moving.All( x => x.GetComponent<Rigidbody>( true ) is { MotionEnabled: true } ), "an unfrozen paste leaves bodies moving" );

			// Constraints kept
			check.True( moving.Any( x => x.GetComponentsInChildren<FixedJoint>( true, true ).Any() ), "constraints are kept by default" );

			// Constraints stripped, wires kept
			var stripped = PasteAndRun( world, new Vector3( 0f, 0f, 700f ), true, false, false );
			check.Equal( 2, stripped.Count, "a stripped paste still has both props" );
			check.True( !stripped.Any( x => x.GetComponentsInChildren<Joint>( true, true ).Any() ), "stripping removes every joint" );
			check.True( !stripped.Any( x => x.GetAllObjects( false ).Any( c => c != x && c.Tags.Has( "constraint" ) ) ), "stripping removes the weld anchors" );
			check.Equal( 2, stripped.Sum( x => x.GetComponentsInChildren<ManualLink>( true, true ).Count() ), "stripping keeps the wire link pair" );

			// Original position
			var original = PasteAndRun( world, null, true, true, true );
			var newA = original.FirstOrDefault( x => x.Name == "blueprint_opt_a" );
			var newB = original.FirstOrDefault( x => x.Name == "blueprint_opt_b" );
			check.True( newA.IsValid() && newB.IsValid(), "an original-position paste needs no aim point" );
			if ( newA.IsValid() && newB.IsValid() )
			{
				check.Near( a.WorldPosition, newA.WorldPosition, 0.1f, "a goes back where it was copied" );
				check.Near( b.WorldPosition, newB.WorldPosition, 0.1f, "b goes back where it was copied" );
				check.Near( 15f, newA.WorldRotation.Angles().yaw, 0.1f, "rotation goes back too" );
			}

			// A turned paste turns the whole contraption around the copy origin.
			var turned = PasteAndRun( world, new Vector3( 0f, 0f, 900f ), true, false, true, 90f );
			var turnedA = turned.FirstOrDefault( x => x.Name == "blueprint_opt_a" );
			var turnedB = turned.FirstOrDefault( x => x.Name == "blueprint_opt_b" );
			if ( turnedA.IsValid() && turnedB.IsValid() )
			{
				var offset = turnedB.WorldPosition - turnedA.WorldPosition;
				check.Near( new Vector3( 0f, 60f, 0f ), offset, 0.1f, "a 90 degree paste turns b's offset" );
				check.Near( 105f, turnedA.WorldRotation.Angles().yaw, 0.1f, "a 90 degree paste turns a" );
			}
			else
			{
				check.True( false, "the turned paste has both props" );
			}
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}

	static List<GameObject> PasteAndRun( BlueprintTestWorld world, Vector3? offset, bool frozen, bool original, bool constraints, float yaw = 0f )
	{
		var request = world.PasteAt( offset ?? Vector3.Zero, yaw );
		if ( offset is null ) request.Point = null;
		request.Frozen = frozen;
		request.AtOriginal = original;
		request.KeepConstraints = constraints;

		var result = world.Paste( request );
		if ( result.Refused || world.Job is null ) return new List<GameObject>();

		world.Job.RunToEnd();
		return world.Job.Roots.Where( x => x.IsValid() ).ToList();
	}
}
