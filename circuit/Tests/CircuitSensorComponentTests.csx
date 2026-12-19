/// <summary>
/// The sensor components' host logic: GPS and gyroscope readings, the speedometer, the ranger's
/// beam and range cap, and the target finder's filters.
/// </summary>
public static class CircuitSensorComponentTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Gps( check, rig );
			Gyroscope( check, rig );
			Speedometer( check, rig );
			Ranger( check, rig );
			TargetFinder( check, rig );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	/// <summary>
	/// A physics box of <paramref name="size"/> units at <paramref name="position"/>, held still.
	/// </summary>
	public static GameObject Box( CircuitTestRig rig, Vector3 position, float size = 32 )
	{
		var go = rig.Object( "circuit_test_box", position );
		go.AddComponent<BoxCollider>().Scale = new Vector3( size );
		var body = go.AddComponent<Rigidbody>();
		body.MotionEnabled = false;
		return go;
	}

	static void Gps( CircuitCheck check, CircuitTestRig rig )
	{
		var gps = rig.Spawn( "sensor.gps", new Vector3( 10, 20, 30 ) );
		rig.Run( 1, 0.1f );
		check.Near( new Vector3( 10, 20, 30 ), CircuitTestRig.Vector( gps, "Position" ), 0.01f, "GPS reads its position" );
		check.Equal( 30.0, CircuitTestRig.Number( gps, "Z" ), "and each axis" );

		gps.WorldPosition = new Vector3( -5, 0, 0 );
		rig.Run( 1, 0.1f );
		check.Equal( -5.0, CircuitTestRig.Number( gps, "X" ), "every tick" );
	}

	static void Gyroscope( CircuitCheck check, CircuitTestRig rig )
	{
		var gyro = rig.Spawn( "sensor.gyroscope" );
		gyro.WorldRotation = new Angles( 0, 90, 0 ).ToRotation();
		rig.Run( 1, 0.1f );
		check.Near( 90f, (float)CircuitTestRig.Number( gyro, "Yaw" ), 0.1f, "the gyroscope reads its yaw" );
		check.Near( 90f, gyro.Output( "Angle" ).Angle.yaw, 0.1f, "and its angle" );
	}

	static void Speedometer( CircuitCheck check, CircuitTestRig rig )
	{
		var meter = (CircuitSpeedometer)rig.Spawn( "sensor.speedometer" );
		rig.Run( 1, 0.5f );
		meter.WorldPosition = new Vector3( 50, 0, 0 );
		rig.Run( 1, 0.5f );
		check.Near( 100f, (float)CircuitTestRig.Number( meter, "Speed" ), 0.1f, "50 units in half a second is 100 a second" );
		check.Near( new Vector3( 100, 0, 0 ), CircuitTestRig.Vector( meter, "Velocity" ), 0.1f, "along x" );

		meter.Relative = true;
		meter.WorldRotation = new Angles( 0, 90, 0 ).ToRotation();
		meter.WorldPosition = new Vector3( 100, 0, 0 );
		rig.Run( 1, 0.5f );
		check.Near( -100f, CircuitTestRig.Vector( meter, "Velocity" ).y, 0.5f, "relative to itself, world +x is its right" );

		rig.Run( 1, 0.5f );
		check.Equal( 0.0, CircuitTestRig.Number( meter, "Speed" ), "standing still is 0" );
	}

	static void Ranger( CircuitCheck check, CircuitTestRig rig )
	{
		var origin = new Vector3( 0, 3000, 2000 );
		var ranger = (CircuitRanger)rig.Spawn( "sensor.ranger", origin );
		var box = Box( rig, origin + new Vector3( 116, 0, 0 ) );
		ranger.Range = 50;
		ranger.Measure();
		check.True( !CircuitTestRig.Bool( ranger, "Hit" ), "nothing within its range" );
		check.Equal( 0.0, CircuitTestRig.Number( ranger, "Distance" ), "so no distance" );

		ranger.Range = 200;
		ranger.Measure();
		check.True( CircuitTestRig.Bool( ranger, "Hit" ), "the box is within 200" );
		check.Near( 100f, (float)CircuitTestRig.Number( ranger, "Distance" ), 0.5f, "its face is 100 away" );
		check.True( ranger.Output( "Entity" ).Entity == box, "and it's the box" );
		check.Near( new Vector3( -1, 0, 0 ), CircuitTestRig.Vector( ranger, "Normal" ), 0.01f, "facing back" );

		rig.Feed( ranger, "Range", 50.0 );
		ranger.Measure();
		check.True( !CircuitTestRig.Bool( ranger, "Hit" ), "the Range input overrides the setting" );

		var limits = CircuitHost.Limits();
		var max = limits.MaxRange;
		try
		{
			limits.MaxRange = 10;
			rig.Feed( ranger, "Range", 1000.0 );
			check.Equal( 10f, ranger.Reach, "the reach stays within MaxRange" );
		}
		finally
		{
			limits.MaxRange = max;
		}
	}

	static void TargetFinder( CircuitCheck check, CircuitTestRig rig )
	{
		var origin = new Vector3( 3000, 3000, 2000 );
		var finder = (CircuitTargetFinder)rig.Spawn( "sensor.target_finder", origin );
		var near = Box( rig, origin + new Vector3( 100, 0, 0 ) );
		var far = Box( rig, origin + new Vector3( 0, 200, 0 ) );
		Box( rig, origin + new Vector3( 0, 0, 900 ) );
		finder.Range = 300;

		finder.Search();
		check.True( CircuitTestRig.Bool( finder, "Found" ), "a target finder finds props" );
		check.True( finder.Output( "Target" ).Entity == near, "the nearest" );
		check.Near( 100f, (float)CircuitTestRig.Number( finder, "Distance" ), 0.5f, "and how far" );
		check.Equal( 2.0, CircuitTestRig.Number( finder, "Count" ), "and counts those in range" );

		near.Enabled = false;
		finder.Search();
		check.True( finder.Output( "Target" ).Entity == far, "the next nearest when it goes" );
		near.Enabled = true;

		finder.Props = false;
		finder.Search();
		check.True( !CircuitTestRig.Bool( finder, "Found" ), "props can be turned off" );
		check.True( !finder.Wants( finder.GameObject ), "it never targets itself" );
		finder.Props = true;
		check.True( finder.Wants( near ), "a prop is wanted" );

		// How often it looks.
		var limits = CircuitHost.Limits();
		var scans = limits.FinderScansPerSecond;
		try
		{
			limits.FinderScansPerSecond = 10;
			check.True( finder.Due( 5000 ), "the first look is due" );
			check.True( !finder.Due( 5000.05 ), "not again within a tenth of a second" );
			check.True( finder.Due( 5000.2 ), "but after it" );
			check.True( finder.Due( 100 ), "a clock that went back (a map change) looks at once" );
			limits.FinderScansPerSecond = 0;
			check.True( finder.Due( 100 ) && finder.Due( 100 ), "0 looks every tick" );
		}
		finally
		{
			limits.FinderScansPerSecond = scans;
		}
	}
}
