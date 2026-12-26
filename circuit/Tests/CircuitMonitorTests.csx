/// <summary>Switching, owner checks, visibility and cadence without changing a player's camera.</summary>
public static class CircuitMonitorTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var monitor = (CircuitMonitor)rig.Spawn( "display.monitor" );
			var first = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			var other = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			Ownable.Set( monitor.GameObject, Connection.Local );
			Ownable.Set( first.GameObject, Connection.Local );
			first.RunEvaluate();
			other.RunEvaluate();
			rig.Feed( monitor, "Camera", CircuitValue.Of( other.GameObject ) );
			check.Equal( Guid.Empty, monitor.FeedId, "no anonymous cameras" );
			rig.Feed( monitor, "Camera", CircuitValue.Of( first.GameObject ) );
			check.True( monitor.ViewFor( Connection.Local ) == first, "first feed" );
			Ownable.Set( other.GameObject, Connection.Local );
			rig.Feed( monitor, "Camera", CircuitValue.Of( other.GameObject ) );
			check.True( monitor.ViewFor( Connection.Local ) == other, "new entity switches feeds" );
			rig.Feed( monitor, "Camera", CircuitValue.Of( monitor.GameObject ) );
			check.Equal( Guid.Empty, monitor.FeedId, "a monitor cannot relay itself" );

			var eye = Vector3.Forward * 100f;
			check.True( CircuitMonitorView.Visible( Vector3.Zero, Vector3.Forward, eye, Vector3.Backward ), "facing monitor" );
			check.True( !CircuitMonitorView.Visible( Vector3.Zero, Vector3.Backward, eye, Vector3.Backward ), "back face" );
			check.True( !CircuitMonitorView.Visible( Vector3.Zero, Vector3.Forward, eye, Vector3.Forward ), "behind viewer" );
			check.True( !CircuitMonitorView.Visible( Vector3.Zero, Vector3.Forward, eye * 6f, Vector3.Backward ), "far away" );
			check.True( CircuitMonitorView.Due( 0, -1 ) && !CircuitMonitorView.Due( 0.09, 0 ) &&
				CircuitMonitorView.Due( 0.1, 0 ), "admission remains limited to ten per second" );
			CheckCapture( check );
			CheckWorldOnly( check, rig );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	// Our cameras leave out the engine's tag for debug drawings, and a Pixels screen does not carry it. Scripts cannot
	// list the engine's own objects: tools/Test-CameraScreens.ps1 shows that the drawings are really gone.
	static void CheckWorldOnly( CircuitCheck check, CircuitTestRig rig )
	{
		var excluded = CircuitMonitorView.WorldOnly();
		foreach ( var tag in new[] { "debugoverlay", "firstperson", "viewmodel", "circuit_monitor_surface" } )
			check.True( excluded.Has( tag ), "a feed leaves out " + tag );

		var scene = Game.ActiveScene;
		if ( scene is null || !scene.Camera.IsValid() ) { check.True( false, "the scene needs a camera" ); return; }
		var at = scene.Camera.WorldPosition + scene.Camera.WorldRotation.Forward * 64f;

		var screen = (CircuitDigitalScreen)rig.Spawn( "display.digital_screen", at );
		// The rig makes the part alone. Its picture needs the housing.
		screen.GameObject.GetOrAddComponent<ModelRenderer>().Model = CircuitLooks.Find( "display.digital_screen" ).Model();
		screen.Picture = CircuitDigitalScreen.Encode( new[] { 0xFF0000, 0, 0, 0x00FF00 } );
		screen.RefreshPlanes();
		check.Equal( 2, screen.Planes.Count, "the backing and the picture" );
		check.True( screen.Planes.All( x => x.IsValid() && !Enumerable.Contains( x.Tags, "debugoverlay" ) ), "a feed shows a Pixels screen" );
		if ( screen.Planes.Count != 2 ) return;
		var first = screen.Planes[0];
		screen.RefreshPlanes();
		check.True( screen.Planes[0] == first && first.IsValid(), "an unchanged picture keeps its planes" );
		var height = first.Position.z;
		screen.WorldPosition += Vector3.Up * 5f;
		screen.RefreshPlanes();
		check.True( screen.Planes[0] == first && first.Position.z > height + 4f, "the planes follow the part" );
		screen.Picture = CircuitDigitalScreen.Encode( new[] { 0, 0, 0, 0x0000FF } );
		screen.RefreshPlanes();
		check.True( screen.Planes.Count == 2 && screen.Planes[0] == first, "a new picture keeps the planes" );
		screen.Dark = true;
		screen.RefreshPlanes();
		check.Equal( 0, screen.Planes.Count, "off draws nothing" );
		check.True( !first.IsValid(), "off leaves nothing behind" );
	}

	// Which cameras stay live, and whose turn it is.
	static void CheckChoice( CircuitCheck check )
	{
		var ids = Enumerable.Range( 0, 10 ).Select( x => Guid.NewGuid() ).ToList();
		var scores = Enumerable.Range( 0, 10 ).Select( x => 10f - x ).ToList();
		var live = CircuitMonitorView.Choose( ids, scores, new List<Guid>(), 8 );
		check.True( live.Count == 8 && !live.Contains( ids[8] ) && !live.Contains( ids[9] ), "the eight best of ten cameras" );
		var shared = Enumerable.Repeat( ids[0], 10 ).ToList();
		check.Equal( 1, CircuitMonitorView.Choose( shared, scores, new List<Guid>(), 8 ).Count, "ten screens on one camera count once" );
		scores[8] = 3.5f;
		check.True( !CircuitMonitorView.Choose( ids, scores, live, 8 ).Contains( ids[8] ), "a slightly better camera does not take over" );
		scores[8] = 9f;
		check.True( CircuitMonitorView.Choose( ids, scores, live, 8 ).Contains( ids[8] ), "a clearly better one does" );
		check.True( CircuitMonitorView.Score( 100, 1, 1 ) > CircuitMonitorView.Score( 200, 1, 1 ) &&
			CircuitMonitorView.Score( 100, 1, 1 ) > CircuitMonitorView.Score( 100, 1, 0.6f ), "near and straight ahead win" );
		var cap = CircuitMonitorView.Interval;
		check.True( CircuitMonitorView.OtherInterval( 1.0 / 100 ) == cap && CircuitMonitorView.OtherInterval( 1.0 / 25 ) == cap * 2 &&
			CircuitMonitorView.OtherInterval( 1 ) == cap * 4, "slow frames slow the other feeds" );
		check.True( CircuitMonitorView.Captures( 4, 1.0 / 60 ) == 1 && CircuitMonitorView.Captures( 5, 1.0 / 60 ) == 2 &&
			CircuitMonitorView.Captures( 8, 1.0 / 144 ) == 1 && CircuitMonitorView.Captures( 8, 1.0 / 30 ) == 1,
			"a second capture only for more than four cameras with frame time to spare" );

		// Eight feeds: none above 15 a second, all 15 where frames allow, and on a slow machine the looked-at one last.
		foreach ( var rate in new[] { 30, 60, 144 } )
		{
			var last = Enumerable.Repeat( -1.0, 8 ).ToArray();
			var count = new int[8];
			var primaryWasLast = false;
			for ( var frame = 0; frame < rate * 10; frame++ )
			{
				var now = 10 + frame / (double)rate;
				for ( var turn = CircuitMonitorView.Captures( 8, 1.0 / rate ); turn > 0; turn-- )
				{
					var next = CircuitMonitorView.Pick( now, last, 0, CircuitMonitorView.OtherInterval( 1.0 / rate ), primaryWasLast );
					if ( next < 0 ) break;
					last[next] = CircuitMonitorView.CaptureStamp( now, last[next], next == 0 );
					count[next]++;
					primaryWasLast = next == 0;
				}
			}
			var label = $"at {rate} fps: {string.Join( ',', count )}";
			check.True( count.All( x => x >= 10 && x <= 151 ), "none stops and none passes the cap " + label );
			check.True( count[0] >= 100 && (rate == 30 || count.All( x => x >= 140 )), "the looked-at feed drops last " + label );
		}
	}

	static void CheckCapture( CircuitCheck check )
	{
		check.True( CircuitMonitorView.Limit == 8 && CircuitMonitorView.ViewerLimit == 2, "eight screen cameras, two on the tablet" );
		CheckChoice( check );
		check.True( CircuitMonitorView.DetailRange( 128f, false ) && !CircuitMonitorView.DetailRange( 128.1f, false ),
			"enter detail at 128 units" );
		check.True( CircuitMonitorView.DetailRange( 160f, true ) && !CircuitMonitorView.DetailRange( 160.1f, true ),
			"retain detail through 160 units" );
		check.True( !CircuitMonitorView.DetailRange( 144f, false ) && CircuitMonitorView.DetailRange( 144f, true ),
			"moving within the transition band preserves the current quality" );
		check.True( !CircuitMonitorView.CaptureDue( 0.066, 0, true ) && CircuitMonitorView.CaptureDue( 1.0 / 15.0, 0, true ),
			"a near feed cannot exceed 15 frames per second" );
		check.True( !CircuitMonitorView.CaptureDue( 0.066, 0, false ) && CircuitMonitorView.CaptureDue( 1.0 / 15.0, 0, false ),
			"nor can any other" );
		check.True( !CircuitMonitorView.CanCapture( false, false, false, false ), "idle feed cannot capture" );
		check.True( CircuitMonitorView.CanCapture( false, true, true, false ), "only due feed can repeat" );

		// Two continuously due feeds must alternate even with a fixed callback order.
		var last = -1;
		for ( var frame = 0; frame < 6; frame++ )
		{
			var winner = -1;
			for ( var slot = 0; slot < 2; slot++ )
			{
				if ( !CircuitMonitorView.CanCapture( winner >= 0, true, last == slot, true ) ) continue;
				check.Equal( -1, winner, "only one capture per frame" );
				winner = slot;
			}
			check.Equal( frame % 2, winner, "a due peer gets the next turn" );
			last = winner;
		}
		check.True( !CircuitMonitorView.CanCapture( true, true, false, false ), "a late update cannot capture twice" );
	}
}
