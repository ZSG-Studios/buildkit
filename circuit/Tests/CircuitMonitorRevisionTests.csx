/// <summary>Viewer permission and host reevaluation after ownership loss with an unchanged Camera input.</summary>
public static class CircuitMonitorRevisionTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var viewer = Connection.Local;
			if ( !Networking.IsHost || viewer is null || viewer.Id == Guid.Empty )
				return "The monitor revision fixture requires a local host connection.";

			var camera = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			var monitor = (CircuitMonitor)rig.Spawn( "display.monitor" );
			Ownable.Set( camera.GameObject, viewer );
			Ownable.Set( monitor.GameObject, viewer );
			camera.RunEvaluate();
			rig.Feed( monitor, "Camera", CircuitValue.Of( camera.GameObject ) );
			var id = camera.GameObject.Id;
			check.True( monitor.FeedId == id && monitor.ViewFor( viewer ) == camera,
				"the host publishes an authorized feed and the owner can view it" );

			var selected = monitor.Input( "Camera" );
			Ownable.Set( camera.GameObject, null );
			check.True( camera.Owner is null && monitor.Owner == viewer && camera.Enabled && camera.GameObject.Active && camera.Broadcasting &&
				!monitor.Off && selected?.Entity == camera.GameObject && monitor.Input( "Camera" ) == selected,
				"only camera ownership changed; the selected entity is still active and broadcasting" );
			check.True( monitor.ViewFor( viewer ) is null, "the viewer immediately loses the picture" );
			// The synchronous suite exercises evaluation. The stock pair checks automatic refresh.
			monitor.RunEvaluate();
			check.Equal( Guid.Empty, monitor.FeedId, "host reevaluation clears the published selection without a new input" );
			check.True( monitor.ViewFor( viewer ) is null && monitor.Input( "Camera" ) == selected,
				"refresh leaves the unchanged selection inaccessible" );

			Ownable.Set( camera.GameObject, viewer );
			monitor.RunEvaluate();
			check.True( monitor.FeedId == id && monitor.ViewFor( viewer ) == camera && monitor.Input( "Camera" ) == selected,
				"regaining ownership republishes the same feed without a new input" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
