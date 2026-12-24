public static class CircuitRangeGuideTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		try
		{
			var root = rig.Object( "guide_test" );
			root.Enabled = false;
			var ranger = root.AddComponent<CircuitRanger>();
			var force = root.AddComponent<CircuitForcer>();
			var latch = root.AddComponent<CircuitWeldLatch>();
			var magnet = root.AddComponent<CircuitMagnet>();
			var finder = root.AddComponent<CircuitTargetFinder>();
			var lamp = root.AddComponent<CircuitLamp>();
			var socket = root.AddComponent<CircuitDataSocket>();
			ranger.Range = 102;
			force.Length = 103;
			latch.Range = 104;
			magnet.Range = 105;
			finder.Range = 106;
			lamp.Radius = 107;
			socket.Range = 108;
			var expected = 102;
			foreach ( var part in new CircuitComponent[] { ranger, force, latch, magnet, finder, lamp, socket } )
			{
				check.True( CircuitRangeGuide.Reach( part ) == expected, "guide range " + expected );
				check.True( CircuitRangeGuide.Directional( part ) == (expected <= 104), "guide shape " + expected );
				expected++;
			}
			finder.TraceOnly = true;
			check.True( CircuitRangeGuide.Directional( finder ), "a trace-only finder is drawn as a beam" );
			finder.TraceOnly = false;
			magnet.Range = 900;
			check.True( CircuitRangeGuide.Reach( magnet ) == 512 && CircuitRangeGuide.Reach( null ) == 0, "range caps" );
			Guest( rig, check );
			check.True( CircuitDoorHardware.Depression( 0 ) == 0 && CircuitDoorHardware.Depression( 0.15 ) == 26 &&
				CircuitDoorHardware.Depression( 0.3 ) > 0 && CircuitDoorHardware.Depression( 0.43 ) == 0, "lever travel" );
			for ( var finish = 0; finish < 4; finish++ )
			{
				var grip = CircuitLooks.Model( CircuitDistrict.Path( CircuitField.Root + "door_grip.vmdl", finish ) );
				check.True( grip is not null && !grip.IsError, "moving grip " + finish );
				foreach ( var kind in new string[] { "key", "keypad", "smart" } )
				{
					var body = CircuitLooks.Model( CircuitDistrict.Path( CircuitField.Root + "door_" + kind + "_base.vmdl", finish ) );
					check.True( body is not null && !body.IsError && Math.Abs( body.Bounds.Maxs.x - 3.05f ) < 0.02f &&
						body.Bounds.Mins.y > -3 && body.Bounds.Maxs.y < 3, "stationary spindle and housing " + kind + finish );
				}
				if ( grip is null || grip.IsError ) continue;
				foreach ( var reverse in new bool[] { false, true } )
				{
					var tip = grip.Bounds.Center;
					var rest = CircuitDoorHardware.GripRotation( reverse, 0 ) * tip;
					var down = CircuitDoorHardware.GripRotation( reverse, 26 ) * tip;
					check.True( rest.z > down.z && (rest.y > 0) == reverse, "downward lever " + finish + reverse + rest + down );
				}
			}
			return check.Result();
		}
		finally { rig.Dispose(); }
	}

	// A guest has neither the wired Range nor the host's limits, only what the host publishes.
	static void Guest( CircuitTestRig rig, CircuitCheck check )
	{
		var ranger = (CircuitRanger)rig.Spawn( "sensor.ranger", new Vector3( 7000, 0, 3000 ) );
		var limits = CircuitHost.Limits();
		var max = limits.MaxRange;
		try
		{
			rig.Feed( ranger, "Range", 300.0 );
			CircuitRangeSync.Publish();
			check.Equal( 300f, CircuitRangeGuide.Reach( ranger, false ), "a guest draws the wired range" );
			limits.MaxRange = 64;
			CircuitRangeSync.Publish();
			check.Equal( 64f, CircuitRangeGuide.Reach( ranger, false ), "and the host's limit" );
		}
		finally { limits.MaxRange = max; }
	}
}
