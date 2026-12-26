/// <summary>The camera pose behind a Video Screen's picture: where it is, when it changes and when it is gone.</summary>
public static class CircuitCameraPoseTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var limits = CircuitHost.Limits();
		var previous = limits.MaxCameraDistance;
		try
		{
			var feed = (CircuitFeedCamera)rig.Spawn( "display.camera", new Vector3( 100, 60, 20 ) );
			var screen = (CircuitMonitor)rig.Spawn( "display.monitor" );
			Ownable.Set( feed.GameObject, Connection.Local );
			Ownable.Set( screen.GameObject, Connection.Local );
			feed.WorldRotation = Rotation.FromYaw( 90f );
			limits.MaxCameraDistance = 1f;
			check.Near( 1f, feed.View().Position.Distance( feed.WorldPosition ), 0.01f, "lens respects a short distance cap" );
			limits.MaxCameraDistance = 256f;
			check.Near( feed.WorldPosition + feed.WorldRotation.Forward * 3.43f + feed.WorldRotation.Up * 0.4f, feed.View().Position, 0.01f, "unwired physical lens" );
			// The frame's clock stands still here and a camera that was just placed has sent its pose already.
			// Off and on again sends the pose of the turned camera at once.
			rig.Feed( feed, "Off", true );
			rig.Feed( feed, "Off", false );
			feed.RunEvaluate();
			check.True( rig.Wire( feed, "Camera", screen, "Camera" ) is null, "feed wired" );
			// Allow the queued initial Entity delivery to reach the monitor.
			rig.Run( 1, 0.02f );
			check.True( feed.Ports.FindInput( "Activate" ) is null && feed.Ports.FindOutput( "Viewing" ) is null, "no player takeover ports" );
			check.True( feed.HasPose && screen.ViewFor( Connection.Local ) == feed, "owner has authorized feed" );
			check.Near( feed.View().Position, feed.FeedPose.Position, 0.01f, "views use the same lens" );
			var position = rig.Spawn( "gate.vector_compose" );
			var angles = rig.Spawn( "gate.angle_compose" );
			rig.Feed( position, "X", 18.0 );
			rig.Feed( angles, "Yaw", 45.0 );
			check.True( rig.Wire( position, "Out", feed, "Position" ) is null && rig.Wire( angles, "Out", feed, "Angle" ) is null, "typed positioning" );
			check.Near( feed.WorldPosition + feed.WorldRotation.Forward * 18f, feed.View().Position, 0.01f, "relative position" );
			check.Near( 135f, feed.View().Rotation.Angles().yaw, 0.01f, "relative angle" );
			rig.Feed( feed, "Off", true );
			check.True( !feed.HasPose && feed.Output( "Camera" ).Entity is null && screen.ViewFor( Connection.Local ) is null, "off clears feed" );
			feed.Relative = false;
			rig.Feed( position, "X", 24.0 );
			rig.Feed( feed, "Off", false );
			check.Near( new Vector3( 24, 0, 0 ), feed.FeedPose.Position, 0.01f, "new world pose on resume" );
			check.Near( feed.View().Position, feed.FeedPose.Position, 0.01f, "both positions match" );
			check.Near( feed.View().Rotation.Forward, feed.FeedPose.Rotation.Forward, 0.01f, "both angles match" );
			feed.Enabled = false;
			check.True( !feed.HasPose && screen.ViewFor( Connection.Local ) is null, "disabled camera clears screen" );
			// The pose is synced state: a copy that comes back has it without the host sending again.
			var kept = feed.FeedPose;
			feed.Enabled = true;
			check.True( feed.HasPose && feed.FeedPose.Position == kept.Position, "the pose survives off and on" );
			// The frame's clock stands still in this test, so a second move waits for the next 0.05 seconds.
			rig.Feed( feed, "Off", true );
			rig.Feed( feed, "Off", false );
			var sent = feed.FeedPose;
			// Position and Angle are wired, so only the distance cap still moves this view.
			limits.MaxCameraDistance = 1f;
			feed.RunEvaluate();
			check.True( CircuitFeedCamera.PoseChanged( sent, feed.View() ) && feed.FeedPose.Position == sent.Position && feed.FeedPose.Rotation == sent.Rotation,
				"at most one pose per 0.05 seconds" );
		}
		finally
		{
			limits.MaxCameraDistance = previous;
			rig.Dispose();
		}
		return check.Result();
	}
}
