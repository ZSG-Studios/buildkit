/// <summary>Modern sensor outputs, independent visibility policies and query exhaustion.</summary>
public static class CircuitSensorVisibilityTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var players = limits.AllowHiddenPlayers;
		var props = limits.AllowHiddenProps;
		var hooks = CircuitHost.Hooks();
		var stand = new CircuitHostStand { Next = hooks.Host };
		hooks.Host = stand;
		try
		{
			Motion( rig, check );
			Beam( rig, check );
			var at = new Vector3( 4300, 4100, 3500 );
			var finder = (CircuitTargetFinder)rig.Spawn( "sensor.target_finder", at );
			finder.Range = 300;
			var player = CircuitSensorComponentTests.Box( rig, at + new Vector3( 100, 0, 0 ) );
			player.Tags.Add( "player" );
			var prop = CircuitSensorComponentTests.Box( rig, at + new Vector3( 0, 150, 0 ) );
			var clear = CircuitSensorComponentTests.Box( rig, at + new Vector3( -200, 0, 0 ) );
			rig.Object( "wall_x", at + new Vector3( 50, 0, 0 ) ).AddComponent<BoxCollider>().Scale = new Vector3( 20 );
			rig.Object( "wall_y", at + new Vector3( 0, 75, 0 ) ).AddComponent<BoxCollider>().Scale = new Vector3( 20 );

			limits.AllowHiddenPlayers = limits.AllowHiddenProps = true;
			Sample( finder, check, clear, 1, "default requires sight" );
			finder.ThroughWalls = true;
			for ( int mask = 0; mask < 4; mask++ )
			{
				limits.AllowHiddenPlayers = (mask & 1) != 0;
				limits.AllowHiddenProps = (mask & 2) != 0;
				var nearest = limits.AllowHiddenPlayers ? player : limits.AllowHiddenProps ? prop : clear;
				var total = 1 + (limits.AllowHiddenPlayers ? 1 : 0) + (limits.AllowHiddenProps ? 1 : 0);
				Sample( finder, check, nearest, total, $"visibility policy {mask}" );
			}

			limits.AllowHiddenPlayers = false;
			stand.QueryRule = part => false;
			Sample( finder, check, prop, 2, "unchecked player excluded, permitted props counted" );
			limits.AllowHiddenProps = false;
			Sample( finder, check, null, 0, "unverified targets excluded" );
			stand.QueryRule = null;
			player.Enabled = prop.Enabled = clear.Enabled = false;
			Sample( finder, check, null, 0, "empty scan clears every output" );
		}
		finally
		{
			stand.QueryRule = null;
			hooks.Host = stand.Next;
			limits.AllowHiddenPlayers = players;
			limits.AllowHiddenProps = props;
			rig.Dispose();
		}
		return check.Result();
	}

	static void Sample( CircuitTargetFinder finder, CircuitCheck check, GameObject expected, int count, string title )
	{
		finder.Search();
		check.True( CircuitTestRig.Bool( finder, "Found" ) == (expected is not null), title + " found" );
		check.True( finder.Output( "Target" ).Entity == expected, title + " target" );
		check.Equal( (double)count, CircuitTestRig.Number( finder, "Count" ), title + " count" );
		check.Near( expected?.WorldPosition ?? Vector3.Zero, CircuitTestRig.Vector( finder, "Position" ), 0.01f, title + " position" );
		var distance = expected is null ? 0f : finder.WorldPosition.Distance( expected.WorldPosition );
		check.Near( distance, (float)CircuitTestRig.Number( finder, "Distance" ), 0.01f, title + " distance" );
	}

	static void Motion( CircuitTestRig rig, CircuitCheck check )
	{
		var sensor = (CircuitGps)rig.Spawn( "sensor.gps" );
		var gate = rig.Spawn( "gate.add" );
		check.True( rig.Wire( sensor, "Speed", gate, "A" ) is null, "speed wired" );
		rig.Run( 1, 0.5f );
		sensor.WorldPosition = new Vector3( 50, 0, 0 );
		rig.Run( 1, 0.5f );
		var speed = CircuitTestRig.Number( sensor, "Speed" );
		check.Near( 100f, (float)speed, 0.01f, "world speed" );
		sensor.Relative = true;
		sensor.ReadoutMode = CircuitMotionFace.Speed;
		sensor.WorldRotation = new Angles( 0, 90, 0 ).ToRotation();
		sensor.WorldPosition = new Vector3( 100, 0, 0 );
		rig.Run( 1, 0.5f );
		check.Equal( speed, CircuitTestRig.Number( sensor, "Speed" ), "rotation preserves speed exactly" );
		check.Near( new Vector3( 0, -100, 0 ), CircuitTestRig.Vector( sensor, "Velocity" ), 0.01f, "local axes" );
		check.True( gate.IsWired( "A" ), "changing display and axes retains wire" );
	}

	static void Beam( CircuitTestRig rig, CircuitCheck check )
	{
		var at = new Vector3( 4300, 3100, 3500 );
		var ranger = (CircuitRanger)rig.Spawn( "sensor.ranger", at );
		var box = CircuitSensorComponentTests.Box( rig, at + new Vector3( 100, 0, 0 ) );
		ranger.Measure();
		box.WorldPosition = at + new Vector3( 0, 100, 0 );
		check.True( ranger.Output( "Entity" ).Entity == box, "last sample held between traces" );
		ranger.Measure();
		check.True( !CircuitTestRig.Bool( ranger, "Hit" ) && ranger.Output( "Entity" ).Entity is null, "miss clears hit and entity" );
		check.Equal( 0.0, CircuitTestRig.Number( ranger, "Distance" ), "miss clears distance" );
		check.Near( Vector3.Zero, CircuitTestRig.Vector( ranger, "Position" ), 0.01f, "miss clears position" );
		check.Near( Vector3.Zero, CircuitTestRig.Vector( ranger, "Normal" ), 0.01f, "miss clears normal" );
	}
}
