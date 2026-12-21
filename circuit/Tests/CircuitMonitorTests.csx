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
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void CheckCapture( CircuitCheck check )
	{
		check.Equal( 2, CircuitMonitorView.Limit, "two local feeds at most" );
		check.True( CircuitMonitorView.DetailRange( 128f, false ) && !CircuitMonitorView.DetailRange( 128.1f, false ),
			"enter detail at 128 units" );
		check.True( CircuitMonitorView.DetailRange( 160f, true ) && !CircuitMonitorView.DetailRange( 160.1f, true ),
			"retain detail through 160 units" );
		check.True( !CircuitMonitorView.DetailRange( 144f, false ) && CircuitMonitorView.DetailRange( 144f, true ),
			"moving within the transition band preserves the current quality" );
		check.True( !CircuitMonitorView.CaptureDue( 0.041, 0, true ) && CircuitMonitorView.CaptureDue( 1.0 / 24.0, 0, true ),
			"near primary uses a 24 Hz schedule" );
		check.True( !CircuitMonitorView.CaptureDue( 0.099, 0, false ) && CircuitMonitorView.CaptureDue( 0.1, 0, false ),
			"far and secondary feeds cannot exceed ten frames per second" );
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
