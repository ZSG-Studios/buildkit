/// <summary>Fading settings retain wires. Close consumes the current Open edge in every mode.</summary>
public static class CircuitDoorActivationTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		try
		{
			var root = rig.Keep( new GameObject( false, "circuit_activation_test" ) );
			root.WorldPosition = new Vector3( 3632, -2960, 4672 );
			Ownable.Set( root, Connection.Local );
			var prop = root.AddComponent<Prop>();
			prop.IsStatic = true;
			prop.Model = Model.Cube;
			var box = root.AddComponent<BoxCollider>();
			box.Scale = prop.Model.Bounds.Size;
			var door = root.AddComponent<CircuitFadingDoor>();
			door.CatalogId = "control.fading_door";
			root.Enabled = true;
			var open = (CircuitConstant)rig.Spawn( "input.constant" );
			var close = (CircuitConstant)rig.Spawn( "input.constant" );
			Ownable.Set( open.GameObject, Connection.Local );
			Ownable.Set( close.GameObject, Connection.Local );
			Drive( open, 0 );
			Drive( close, 0 );
			check.Equal( null, rig.Wire( open, "Out", door, "Open" ), "Open wired" );
			check.Equal( null, rig.Wire( close, "Out", door, "Close" ), "Close wired" );
			var opener = door.WireInto( "Open" );
			var closer = door.WireInto( "Close" );
			door.Seconds = 3;
			foreach ( var mode in new[] { CircuitDoorActivation.Timed, CircuitDoorActivation.Hold, CircuitDoorActivation.Toggle } )
			{
				door.Activation = mode;
				Drive( open, 1 );
				check.True( door.IsOpen && box.Tags.Has( "noclip" ), mode + " opens" );
				Drive( close, 1 );
				Drive( open, 0 );
				Drive( open, 1 );
				Drive( close, 0 );
				check.True( !door.IsOpen && !box.Tags.Has( "noclip" ), mode + " Close consumes held signal" );
				Drive( open, 0 );
			}

			Drive( open, 1 );
			Drive( open, 0 );
			door.RunThink( 5 );
			check.True( door.IsOpen, "Toggle persists past timer" );
			Drive( open, 1 );
			check.True( !door.IsOpen, "next Toggle pulse closes" );
			door.Activation = CircuitDoorActivation.Hold;
			CircuitSystem.Step( 0 );
			check.True( !door.IsOpen, "switch under held signal cannot open" );
			Drive( open, 0 );
			Drive( open, 1 );
			door.RunThink( 5 );
			check.True( door.IsOpen, "Hold persists while powered" );
			Drive( open, 0 );
			check.True( !door.IsOpen, "Hold closes on release" );
			door.Activation = (CircuitDoorActivation)99;
			check.True( door.Activation == CircuitDoorActivation.Timed, "unknown modes cannot leave doors latched" );
			Drive( open, 1 );
			door.RunThink( 2 );
			Drive( open, 0 );
			Drive( open, 1 );
			door.RunThink( 2 );
			check.True( door.IsOpen, "second timed pulse gets a full interval" );
			door.RunThink( 1.1f );
			check.True( !door.IsOpen && !box.Tags.Has( "noclip" ), "held high cannot extend an interval" );
			BlockedHold( check, rig, door, box, open, close );
			BlockedPulseModes( check, rig, door, box, open );
			check.True( opener == door.WireInto( "Open" ) && closer == door.WireInto( "Close" ), "same wires after edits" );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void BlockedHold( CircuitCheck check, CircuitTestRig rig, CircuitFadingDoor door, BoxCollider box,
		CircuitConstant open, CircuitConstant close )
	{
		var root = door.GameObject;
		var obstacle = rig.Keep( new GameObject( false, "circuit_activation_obstacle" ) );
		obstacle.Tags.Add( "player" );
		obstacle.Tags.Add( "circuit_activation_test_obstacle" );
		obstacle.WorldPosition = root.WorldTransform.PointToWorld( box.Center );
		obstacle.AddComponent<BoxCollider>().Scale = new Vector3( 8f, 8f, 24f );

		if ( !BeginBlockedRelease( check, door, box, open, obstacle, "repower" ) ) return;
		Drive( open, 1 );
		obstacle.Enabled = false;
		CircuitSystem.Step( 0.125f );
		CheckDoor( check, door, box, true, "repowered Hold stays passable after the obstacle clears" );
		Drive( open, 0 );
		CheckDoor( check, door, box, false, "subsequent unpowered Hold closes in the clear" );

		foreach ( var pulse in new[] { false, true } )
		{
			var phase = pulse ? "short Close pulse" : "held Close";
			if ( !BeginBlockedRelease( check, door, box, open, obstacle, phase ) ) return;
			// No positive time passes between the release and this override.
			Drive( close, 1 );
			if ( pulse ) Drive( close, 0 );
			Drive( open, 1 );
			CheckDoor( check, door, box, true, phase + " cannot solidify the occupied door" );
			obstacle.Enabled = false;
			CircuitSystem.Step( 0.125f );
			CheckDoor( check, door, box, false, phase + " overrides repower once clear" );
			Drive( close, 0 );
			CheckDoor( check, door, box, false, phase + " consumed the current Open signal" );
			Drive( open, 0 );
		}

		if ( !BeginBlockedRelease( check, door, box, open, obstacle, "mode change" ) ) return;
		Drive( open, 1 );
		door.Activation = CircuitDoorActivation.Toggle;
		CheckDoor( check, door, box, true, "mode change cannot solidify the occupied door" );
		obstacle.Enabled = false;
		CircuitSystem.Step( 0.125f );
		CheckDoor( check, door, box, false, "mode change closes once clear without replaying held Open" );
		Drive( open, 0 );
	}

	static bool BeginBlockedRelease( CircuitCheck check, CircuitFadingDoor door, BoxCollider box,
		CircuitConstant open, GameObject obstacle, string phase )
	{
		door.Activation = CircuitDoorActivation.Hold;
		Drive( open, 0 );
		Drive( open, 1 );
		CheckDoor( check, door, box, true, phase + " starts open and powered" );
		if ( !door.IsOpen || !box.Tags.Has( "noclip" ) ) return false;

		obstacle.Enabled = true;
		var root = door.GameObject;
		var pose = root.WorldTransform;
		var center = pose.PointToWorld( box.Center );
		var overlap = root.Scene.Trace.Box( box.Scale * pose.Scale, center, center + pose.Rotation.Forward * 0.01f )
			.Rotated( pose.Rotation ).WithTag( "circuit_activation_test_obstacle" ).IgnoreGameObjectHierarchy( root ).Run();
		var occupied = overlap.Hit || overlap.StartedSolid;
		check.True( occupied, phase + " fixture occupies the door's closing volume" );
		if ( !occupied ) return false;

		Drive( open, 0 );
		CheckDoor( check, door, box, true, phase + " dropping Open leaves the occupied door passable" );
		return door.IsOpen && box.Tags.Has( "noclip" );
	}

	static void BlockedPulseModes( CircuitCheck check, CircuitTestRig rig, CircuitFadingDoor door, BoxCollider box,
		CircuitConstant open )
	{
		const string tag = "circuit_be_pulse";
		var root = door.GameObject;
		var pose = root.WorldTransform;
		var center = pose.PointToWorld( box.Center );
		var obstacle = rig.Keep( new GameObject( false, tag ) );
		obstacle.Tags.Add( "player" );
		obstacle.Tags.Add( tag );
		obstacle.WorldPosition = center;
		obstacle.AddComponent<BoxCollider>().Scale = new Vector3( 8f, 8f, 24f );
		obstacle.Enabled = true;
		var overlap = root.Scene.Trace.Box( box.Scale * pose.Scale, center, center + pose.Rotation.Forward * 0.01f )
			.Rotated( pose.Rotation ).WithTag( tag ).IgnoreGameObjectHierarchy( root ).Run();
		obstacle.Enabled = false;
		var occupied = overlap.Hit || overlap.StartedSolid;
		check.True( occupied, "Timed and Toggle fixture occupies the actual closing volume" );
		if ( !occupied ) return;

		door.Activation = CircuitDoorActivation.Timed;
		door.Seconds = 3;
		Drive( open, 0 );
		Drive( open, 1 );
		CheckDoor( check, door, box, true, "Timed opens before obstruction" );
		obstacle.Enabled = true;
		CircuitSystem.Step( 3.125f );
		CheckDoor( check, door, box, true, "expired Timed waits while occupied" );
		Drive( open, 0 );
		Drive( open, 1 );
		obstacle.Enabled = false;
		CircuitSystem.Step( 0.125f );
		CheckDoor( check, door, box, true, "fresh Timed pulse prevents closure when obstruction clears" );
		CircuitSystem.Step( 2.5f );
		CheckDoor( check, door, box, true, "fresh Timed pulse lasts through 2.625 seconds" );
		CircuitSystem.Step( 0.5f );
		CheckDoor( check, door, box, false, "fresh Timed interval expires with Open still high" );
		CircuitSystem.Step( 0.125f );
		CheckDoor( check, door, box, false, "held Timed Open does not replay after expiry" );

		door.Activation = CircuitDoorActivation.Toggle;
		Drive( open, 0 );
		Drive( open, 1 );
		CheckDoor( check, door, box, true, "Toggle opens before obstruction" );
		obstacle.Enabled = true;
		Drive( open, 0 );
		Drive( open, 1 );
		CircuitSystem.Step( 0.125f );
		CheckDoor( check, door, box, true, "Toggle off waits while occupied" );
		Drive( open, 0 );
		Drive( open, 1 );
		CheckDoor( check, door, box, true, "next Toggle pulse reverses the blocked off request" );
		obstacle.Enabled = false;
		CircuitSystem.Step( 0.25f );
		CheckDoor( check, door, box, true, "Toggle stays open after clearance and while held" );
		Drive( open, 0 );
		Drive( open, 1 );
		CheckDoor( check, door, box, false, "next distinct Toggle pulse closes in the clear" );
		CircuitSystem.Step( 0.125f );
		CheckDoor( check, door, box, false, "held Toggle Open does not replay after closure" );
		Drive( open, 0 );
	}

	static void CheckDoor( CircuitCheck check, CircuitFadingDoor door, BoxCollider box, bool open, string phase )
	{
		check.True( door.IsOpen == open && door.Output( "IsOpen" )?.IsOn == open && box.Tags.Has( "noclip" ) == open, phase );
	}

	static void Drive( CircuitConstant source, float level )
	{
		CircuitSystem.Step( 0 );
		source.Value = level;
		CircuitSystem.Step( 0 );
	}
}
