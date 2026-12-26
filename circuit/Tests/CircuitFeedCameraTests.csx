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
			check.True( CircuitMonitorView.Live( feed ) == CircuitField.Uses( feed.GameObject, "cctv" ) && CircuitFeedViewer.Owned( feed ), "the tablet takes the player's own camera" );
			Ownable.Set( feed.GameObject, null );
			check.True( feed.HasPose && !CircuitFeedViewer.Owned( feed ) && !CircuitMonitorView.Live( feed ), "everyone has the pose, the tablet stays private" );
			check.True( monitor.ViewFor( Connection.Local ) is null, "a camera that changed owner leaves the Screen at once" );
			monitor.RunEvaluate();
			check.Equal( Guid.Empty, monitor.FeedId, "the host refuses a camera of another owner" );
			Ownable.Set( feed.GameObject, Connection.Local );
			monitor.RunEvaluate();
			rig.Feed( feed, "Off", true );
			check.True( !feed.Broadcasting && monitor.ViewFor( Connection.Local ) is null, "source off stops viewing" );
			rig.Feed( feed, "Off", false );
			rig.Run( 2, 0.015f );
			check.True( monitor.ViewFor( Connection.Local ) == feed, "the same wire resumes" );
			rig.Feed( monitor, "Off", true );
			check.Equal( Guid.Empty, monitor.FeedId, "monitor off clears selection" );
			rig.Feed( monitor, "Off", false );
			check.True( monitor.ViewFor( Connection.Local ) == feed, "monitor resumes the input" );
			CheckWiredObjects( check, rig );
			feed.Enabled = false;
			check.True( monitor.ViewFor( Connection.Local ) is null, "disabled source invalidates an existing view" );
			monitor.Enabled = false;
			check.Equal( Guid.Empty, monitor.FeedId, "disabled monitor clears selection" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	// A freshly placed camera (Relative on) with an object or a sensor's place wired straight in.
	static void CheckWiredObjects( CircuitCheck check, CircuitTestRig rig )
	{
		var camera = (CircuitFeedCamera)rig.Spawn( "display.camera", new Vector3( 0, 200, 0 ) );
		var thing = (CircuitFeedCamera)rig.Spawn( "display.camera", new Vector3( 120, 320, 40 ) );
		thing.RunEvaluate();
		bool LooksAt( Transform view ) => Vector3.Dot( view.Rotation.Forward, (thing.WorldPosition - view.Position).Normal ) > 0.99f;
		bool AtOwnLens( Transform view ) => view.Position.Distance( camera.WorldPosition ) < 8f;

		check.Equal( null, rig.Wire( thing, "Camera", camera, "Position" ), "an object wires into Position" );
		rig.Run( 2, 0.015f );
		var view = camera.View();
		check.True( LooksAt( view ) && AtOwnLens( view ), "an object in Position is looked at from the camera" );
		camera.Relative = false;
		check.True( camera.View().Position.Distance( thing.WorldPosition ) < 1f, "with Relative off the view is from that place, as before" );
		camera.Relative = true;

		var other = (CircuitFeedCamera)rig.Spawn( "display.camera", new Vector3( 0, 400, 0 ) );
		check.Equal( null, rig.Wire( thing, "Camera", other, "Angle" ), "an object wires into Angle" );
		rig.Run( 2, 0.015f );
		view = other.View();
		check.True( Vector3.Dot( view.Rotation.Forward, (thing.WorldPosition - view.Position).Normal ) > 0.99f &&
			view.Position.Distance( other.WorldPosition ) < 8f, "an object in Angle is looked at" );
		// A sensor's Position: a place in the world for a new camera, an offset for one saved before.
		var gps = rig.Spawn( "sensor.gps", new Vector3( 120, 520, 40 ) );
		var sensed = (CircuitFeedCamera)rig.Spawn( "display.camera", new Vector3( 0, 600, 0 ) );
		check.True( sensed.WorldPlaces, "a newly placed camera carries the mark" );
		check.Equal( null, rig.Wire( gps, "Position", sensed, "Position" ), "a sensor's Position wires into Position" );
		rig.Run( 2, 0.015f );
		view = sensed.View();
		check.True( view.Position.Distance( sensed.WorldPosition ) < 8f &&
			Vector3.Dot( view.Rotation.Forward, (gps.WorldPosition - view.Position).Normal ) > 0.99f, "a new camera looks at the sensed place" );
		sensed.WorldPlaces = false;
		check.True( sensed.View().Position.Distance( sensed.WorldTransform.PointToWorld( gps.WorldPosition ) ) < 1f,
			"a camera saved before the mark takes it as an offset, as it always did" );

		check.True( CircuitFeedCamera.OwnTag( camera.GameObject.Id ).Length <= 32 &&
			CircuitFeedCamera.OwnTag( camera.GameObject.Id ) != CircuitFeedCamera.OwnTag( thing.GameObject.Id ), "each camera has its own tag to leave out" );
	}

	/// <summary>Needs one real guest: the host sees a guest's feed, and no Screen takes another player's camera.
	/// tools/Test-CameraScreens.ps1 runs it.</summary>
	public static string OtherOwner()
	{
		var guest = Connection.All.FirstOrDefault( peer => !peer.IsHost );
		if ( !Networking.IsHost || Connection.Local is null || guest is null ) return "requires a host and one real guest";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var feed = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			var monitor = (CircuitMonitor)rig.Spawn( "display.monitor", new Vector3( 80, 0, 0 ) );
			Ownable.Set( feed.GameObject, guest );
			Ownable.Set( monitor.GameObject, guest );
			feed.RunEvaluate();
			rig.Feed( monitor, "Camera", CircuitValue.Of( feed.GameObject ) );
			check.True( feed.HasPose && monitor.ViewFor( Connection.Local ) == feed && monitor.ViewFor( guest ) == feed, "host and guest both see the guest's feed" );
			check.True( !CircuitFeedViewer.Owned( feed ) && !CircuitMonitorView.Live( feed ), "the host's tablet does not" );
			Ownable.Set( monitor.GameObject, Connection.Local );
			check.True( monitor.ViewFor( Connection.Local ) is null && monitor.ViewFor( guest ) is null, "a new Screen owner clears it for everyone" );
			monitor.RunEvaluate();
			check.Equal( Guid.Empty, monitor.FeedId, "the host's Screen refuses the guest's camera" );
			Ownable.Set( feed.GameObject, Connection.Local );
			Ownable.Set( monitor.GameObject, guest );
			monitor.RunEvaluate();
			check.Equal( Guid.Empty, monitor.FeedId, "the guest's Screen refuses the host's camera" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
