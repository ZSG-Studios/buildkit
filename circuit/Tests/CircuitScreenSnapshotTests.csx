/// <summary>Replay published state into fresh displays, without replaying input events.</summary>
public static class CircuitScreenSnapshotTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var rate = limits.ScreenUpdatesPerSecond;
		var pool = CircuitLookPanels.Ensure( Game.ActiveScene );
		try
		{
			limits.ScreenUpdatesPerSecond = 0;
			var graph = (CircuitMeterScreen)rig.Spawn( "display.graph" );
			graph.Maximum = 20;
			check.True( !CircuitMeterScreen.Accepts( "display.graph", "{\"Minimum\":20}", graph ), "partial invalid edit" );
			check.True( CircuitMeterScreen.Accepts( "display.graph", "{\"Minimum\":30,\"Maximum\":40}", graph ), "both limits may move" );
			check.True( CircuitMeterScreen.Accepts( "display.gauge", "{\"Minimum\":30}", graph ), "new mode uses new defaults" );
			check.True( !CircuitMeterScreen.Accepts( "display.progress", "{\"Maximum\":null}" ), "null rejected" );
			check.True( !CircuitMeterScreen.Accepts( "display.progress", "{\"Maximum\":\"NaN\"}" ), "invalid number rejected" );
			check.Equal( 20f, graph.Maximum, "preflight is read only" );
			rig.Feed( graph, "Value", 20.0 );
			graph.RunThink( 0.1f );
			check.True( graph.Shown.EndsWith( "\n█" ), "one sample" );
			graph.Maximum = 100;
			graph.RunEvaluate();
			check.True( graph.Shown.EndsWith( "\n▂" ), "rescale previous sample" );
			var sends = graph.Sends;
			for ( var i = 0; i < 40; i++ ) rig.Feed( graph, "Value", 100.0 + i );
			check.Equal( sends, graph.Sends, "input storm waits for sample clock" );
			graph.RunThink( 0.099f );
			check.Equal( sends, graph.Sends, "below sample interval" );
			graph.RunThink( 0.001f );
			check.True( graph.Shown.StartsWith( "139" ) && graph.Shown.EndsWith( "▂█" ), "latest unclipped number, clamped trace" );
			graph.RunThink( 3f );
			check.Equal( 3, graph.Shown.Split( '\n' ).Last().Length, "no catch-up burst" );
			for ( var i = 0; i < 30; i++ ) graph.RunThink( 0.1f );
			check.Equal( 24, graph.Shown.Split( '\n' ).Last().Length, "bounded history" );
			Replay( rig, check, pool, graph );
			foreach ( var id in new[] { "display.progress", "display.gauge", "display.text_screen" } )
			{
				var screen = (CircuitScreen)rig.Spawn( id );
				rig.Feed( screen, "Value", -17.0 );
				check.True( screen.Shown.Contains( "-17" ), id + " raw value" );
				if ( id == "display.progress" ) check.True( screen.Shown.EndsWith( "░░░░░░░░░░░░" ), "empty progress" );
				if ( id == "display.gauge" ) check.True( screen.Shown.Contains( "←" ), "low stop" );
				Replay( rig, check, pool, screen );
			}
			var console = (CircuitConsoleScreen)rig.Spawn( "display.console_screen" );
			rig.Feed( console, "Text", "RIG" );
			rig.Feed( console, "Write", true );
			check.Equal( "RIG", console.Shown, "console line" );
			Replay( rig, check, pool, console );

			var feed = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			Ownable.Set( feed.GameObject, Connection.Local );
			feed.RunEvaluate();
			var video = (CircuitMonitor)rig.Spawn( "display.monitor" );
			Ownable.Set( video.GameObject, Connection.Local );
			video.FeedId = feed.GameObject.Id;
			check.True( video.ViewFor( Connection.Local ) == feed, "video snapshot resolves authorized camera" );
			check.True( video.ViewFor( null ) is null, "snapshot grants no viewing rights" );
			rig.Feed( feed, "Off", true );
			check.True( video.ViewFor( Connection.Local ) is null, "old snapshot loses disabled feed" );
			// Pixel snapshots, including a clear at unchanged resolution, run in CircuitDisplayComponentTests.
		}
		finally
		{
			limits.ScreenUpdatesPerSecond = rate;
			rig.Dispose();
			pool.Refresh();
		}
		return check.Result();
	}

	static void Replay( CircuitTestRig rig, CircuitCheck check, CircuitLookPanels pool, CircuitScreen screen )
	{
		var camera = Game.ActiveScene.Camera;
		var model = CircuitLooks.Find( screen.CatalogId )?.Model();
		if ( model is null || model.IsError || model.Name != "circuit/field/monitor.vmdl" )
		{
			check.True( false, screen.CatalogId + " snapshot requires the authored monitor" );
			return;
		}
		// Mount the housing before activation, as the host spawner does. Only Shown is replayed.
		var root = rig.Object( "circuit_test_snapshot_" + screen.CatalogId, camera.WorldPosition + camera.WorldRotation.Forward * 100 );
		root.WorldRotation = Rotation.LookAt( -camera.WorldRotation.Forward, camera.WorldRotation.Up );
		root.AddComponent<ModelRenderer>().Model = model;
		var replica = (CircuitScreen)CircuitCatalog.Find( screen.CatalogId ).Create( root );
		replica.CatalogId = screen.CatalogId;
		replica.Shown = screen.Shown;
		var passes = CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 2;
		for ( var i = 0; i < passes; i++ ) pool.Refresh();
		check.Equal( screen.Shown, pool.TextFor( replica.GameObject ), screen.CatalogId + " first render from snapshot" );
		replica.Enabled = false;
	}
}
