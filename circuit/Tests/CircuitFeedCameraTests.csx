/// <summary>Direct Entity wire, host controls and invalidation without creating a render target.</summary>
public static class CircuitFeedCameraTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var feed = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			var monitor = (CircuitMonitor)rig.Spawn( "display.monitor", new Vector3( 80, 0, 0 ) );
			Ownable.Set( feed.GameObject, Connection.Local );
			Ownable.Set( monitor.GameObject, Connection.Local );
			feed.RunEvaluate();
			check.True( feed.Output( "Camera" ).Entity == feed.GameObject, "source publishes its entity" );
			check.Equal( null, rig.Wire( feed, "Camera", monitor, "Camera" ), "camera wire accepted" );
			rig.Run( 2, 0.015f );
			check.Equal( feed.GameObject.Id, monitor.FeedId, "host publishes the selected camera" );
			check.True( monitor.ViewFor( Connection.Local ) == feed, "owner resolves the live camera" );
			check.True( monitor.ViewFor( null ) is null, "a missing viewer cannot access a feed" );
			rig.Feed( feed, "Off", true );
			check.True( !feed.Broadcasting && monitor.ViewFor( Connection.Local ) is null, "source off stops viewing" );
			rig.Feed( feed, "Off", false );
			rig.Run( 2, 0.015f );
			check.True( monitor.ViewFor( Connection.Local ) == feed, "the same wire resumes" );
			rig.Feed( monitor, "Off", true );
			check.Equal( Guid.Empty, monitor.FeedId, "monitor off clears selection" );
			rig.Feed( monitor, "Off", false );
			check.True( monitor.ViewFor( Connection.Local ) == feed, "monitor resumes the input" );
			feed.Enabled = false;
			check.True( monitor.ViewFor( Connection.Local ) is null, "disabled source invalidates an existing view" );
			monitor.Enabled = false;
			check.Equal( Guid.Empty, monitor.FeedId, "disabled monitor clears selection" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
