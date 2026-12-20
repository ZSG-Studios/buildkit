/// <summary>
/// Paste options: frozen or moving bodies, at the original position, turned with the view, and keeping
/// or stripping constraints while wires always stay.
/// </summary>
public static class BlueprintPasteOptionsTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 8 );
		try
		{
			var steamId = world.Caller.SteamId.ToString();
			var hierarchyPrefix = steamId.Length == 17 ? "[" + steamId + "] " : "";
			var a = world.Prop( Vector3.Zero, "blueprint_opt_a" );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ), "blueprint_opt_b" );
			a.WorldRotation = Rotation.FromYaw( 15f );
			world.Weld( a, b );
			world.Link( a, b );
			check.Equal( null, world.Copy( a ), "the contraption copies" );

			var frozen = world.PasteNow( new Vector3( 0f, 0f, 300f ), frozen: true );
			check.True( frozen.Count == 2 && frozen.All( x => x.GetComponent<Rigidbody>( true ) is { MotionEnabled: false } ), "a frozen paste stops every body" );

			var moving = world.PasteNow( new Vector3( 0f, 0f, 500f ), frozen: false );
			check.True( moving.Count == 2 && moving.All( x => x.GetComponent<Rigidbody>( true ) is { MotionEnabled: true } ), "an unfrozen paste leaves bodies moving" );
			check.True( moving.Any( x => x.GetComponentsInChildren<FixedJoint>( true, true ).Any() ), "constraints are kept by default" );

			var stripped = world.PasteNow( new Vector3( 0f, 0f, 700f ), constraints: false );
			check.Equal( 2, stripped.Count, "a stripped paste still has both props" );
			check.True( !stripped.Any( x => x.GetComponentsInChildren<Joint>( true, true ).Any() ), "stripping removes every joint" );
			check.True( !stripped.Any( x => x.GetAllObjects( false ).Any( c => c != x && c.Tags.Has( "constraint" ) ) ), "stripping removes the weld anchors" );
			check.Equal( 2, stripped.Sum( x => x.GetComponentsInChildren<ManualLink>( true, true ).Count() ), "stripping keeps the wire link pair" );

			var original = world.PasteNow( null, original: true );
			var newA = original.FirstOrDefault( x => x.Name == hierarchyPrefix + "blueprint_opt_a" );
			var newB = original.FirstOrDefault( x => x.Name == hierarchyPrefix + "blueprint_opt_b" );
			check.True( newA.IsValid() && newB.IsValid(), "an original-position paste needs no aim point" );
			if ( newA.IsValid() && newB.IsValid() )
			{
				check.Near( a.WorldPosition, newA.WorldPosition, 0.1f, "a goes back where it was copied" );
				check.Near( b.WorldPosition, newB.WorldPosition, 0.1f, "b goes back where it was copied" );
				check.Near( 15f, newA.WorldRotation.Angles().yaw, 0.1f, "rotation goes back too" );
			}

			// A turned paste turns the whole contraption around the copy origin.
			var turned = world.PasteNow( new Vector3( 0f, 0f, 900f ), yaw: 90f );
			var turnedA = turned.FirstOrDefault( x => x.Name == hierarchyPrefix + "blueprint_opt_a" );
			var turnedB = turned.FirstOrDefault( x => x.Name == hierarchyPrefix + "blueprint_opt_b" );
			check.True( turnedA.IsValid() && turnedB.IsValid(), "the turned paste has both props" );
			if ( turnedA.IsValid() && turnedB.IsValid() )
			{
				check.Near( new Vector3( 0f, 60f, 0f ), turnedB.WorldPosition - turnedA.WorldPosition, 0.1f, "a 90 degree paste turns b's offset" );
				check.Near( 105f, turnedA.WorldRotation.Angles().yaw, 0.1f, "a 90 degree paste turns a" );
			}
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
