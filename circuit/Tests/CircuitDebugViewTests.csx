/// <summary>
/// The Wire debug view through the drawer the held tool calls: every tracing part is drawn
/// without being aimed at, lines stop where the trace stops, and the finder's trace option.
/// </summary>
public static class CircuitDebugViewTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		Cover( check );
		var scene = Game.ActiveScene;
		if ( !scene.Camera.IsValid() ) return "A playing camera is required";
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var queries = limits.FinderScansPerSecond;
		try
		{
			limits.FinderScansPerSecond = 0;
			var origin = scene.Camera.WorldPosition + Vector3.Up * 600;

			var ranger = (CircuitRanger)rig.Spawn( "sensor.ranger", origin );
			ranger.Range = 200;
			Box( rig, origin + Vector3.Forward * 116 );

			var other = origin + Vector3.Right * 400;
			var finder = (CircuitTargetFinder)rig.Spawn( "sensor.target_finder", other );
			finder.Range = 200;
			var ahead = Box( rig, other + Vector3.Forward * 150 );
			var beside = Box( rig, other + Vector3.Right * 80 );

			rig.Run( 2, 0.25f );
			// Lines with no port cards, and with cards that are nowhere near them: drawing one once called itself
			// until the game closed.
			CircuitWireDrawer.DrawHeld( scene );
			CircuitWireDrawer.DrawHeld( scene, new CircuitDebugCover( origin, Rotation.Identity, origin - Vector3.Forward * 100, Rotation.Identity, 40, 20 ) );

			var beam = CircuitDebugView.Last().Lines.FirstOrDefault( x => x.Part == ranger );
			check.True( beam is not null && beam.Hit, "an unaimed ranger draws its beam" );
			if ( beam is not null )
				check.Near( origin + Vector3.Forward * 100, beam.To, 1f, "the beam stops on the box face" );

			check.True( CircuitDebugView.Last().Spheres.Any( x => x.Part == finder && x.To.x == 200 ), "the finder shows its range" );
			check.Equal( 2, CircuitDebugView.Last().Lines.Count( x => x.Part == finder ), "a sight line to each candidate" );
			check.Equal( 2.0, CircuitTestRig.Number( finder, "Count" ), "it counts all around by default" );

			finder.TraceOnly = true;
			rig.Run( 2, 0.25f );
			CircuitWireDrawer.DrawHeld( scene );
			check.Equal( 1.0, CircuitTestRig.Number( finder, "Count" ), "trace only sees what is straight ahead" );
			check.True( finder.Output( "Target" ).Entity == ahead && finder.Output( "Target" ).Entity != beside, "the box ahead" );
			var sight = CircuitDebugView.Last().Lines.FirstOrDefault( x => x.Part == finder );
			check.True( sight is not null && sight.Hit, "trace only draws a beam" );
			check.True( !CircuitDebugView.Last().Spheres.Any( x => x.Part == finder ), "and no range sphere" );
		}
		finally
		{
			limits.FinderScansPerSecond = queries;
			rig.Dispose();
		}
		return check.Result();
	}

	// Cards 40 wide and 20 high, 100 ahead of an eye at the origin.
	static void Cover( CircuitCheck check )
	{
		var cards = new CircuitDebugCover( Vector3.Zero, Rotation.Identity, Vector3.Forward * 100, Rotation.Identity, 40, 20 );
		var right = Rotation.Identity.Right;
		var across = Vector3.Forward * 200 - right * 80;
		check.True( cards.Hidden( across, across + right * 160, out var enter, out var leave ), "a line behind the cards is cut" );
		check.True( enter > 0.2f && enter < 0.26f && leave > 0.74f && leave < 0.8f, "at the cards' edges" );
		var over = Vector3.Forward * 200 + Vector3.Up * 60;
		check.True( !cards.Hidden( over - right * 80, over + right * 80, out _, out _ ), "a line past them stays whole" );
		check.True( !cards.Hidden( -Vector3.Forward * 50, -Vector3.Forward * 50 + right * 9, out _, out _ ), "so does one behind the eye" );
		check.True( cards.CoversText( Vector3.Forward * 100, 14 ), "a label on the cards is left out" );
		check.True( cards.CoversText( Vector3.Forward * 100 - right * 32, 14 ), "and one that reaches into them" );
		check.True( !cards.CoversText( Vector3.Forward * 100 + Vector3.Up * 20, 14 ), "a label above them shows" );
	}

	static GameObject Box( CircuitTestRig rig, Vector3 position )
	{
		var go = rig.Object( "circuit_debug_box", position );
		go.AddComponent<BoxCollider>().Scale = 32;
		go.AddComponent<Rigidbody>().MotionEnabled = false;
		return go;
	}
}
