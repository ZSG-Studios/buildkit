/// <summary>Only the authorized Video Screen receives the camera pose.</summary>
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
		}
		finally
		{
			limits.MaxCameraDistance = previous;
			rig.Dispose();
		}
		return check.Result();
	}
}
