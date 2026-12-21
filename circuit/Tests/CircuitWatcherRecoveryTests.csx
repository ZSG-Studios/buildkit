/// <summary>Client watch timing only. No RPCs or changes to the host watch table.</summary>
public static class CircuitWatcherRecoveryTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var watcher = new CircuitWatcher();
		try
		{
			var pulse = rig.Spawn( "gate.pulse" );
			var other = rig.Spawn( "gate.add" );
			pulse.Readout = "old";
			check.True( watcher.Due( pulse, 10 ) && pulse.Readout is null, "fresh watch clears stale data" );
			var retries = 0;
			for ( var frame = 1; frame <= 240; frame++ )
			{
				if ( !watcher.Due( pulse, 10 + frame / 120.0 ) ) continue;
				retries++;
				check.True( frame == 120 || frame == 240, "retry only on a full second" );
			}
			check.Equal( 2, retries, "two unanswered seconds at 120 fps" );
			check.True( !watcher.Due( pulse, 12 ) && !watcher.Due( other, 12.1 ), "retry shares switch throttle" );
			pulse.Readout = "";
			check.True( !watcher.Due( pulse, 13 ) && pulse.Readout == "", "empty reply ends recovery" );
			check.True( !watcher.Due( pulse, 90 ), "stable empty reply stays quiet" );

			other.Readout = "old";
			check.True( watcher.Due( other, 91 ) && pulse.Readout is null && other.Readout is null,
				"switch clears both readouts" );
			other.Readout = "Out = 3";
			check.True( !watcher.Due( other, 92 ) && !watcher.Due( other, 200 ) && other.Readout == "Out = 3",
				"first value wins over retry and remains visible" );
			watcher.Forget();
			check.True( watcher.Watching is null && other.Readout is null && !watcher.Due( null, 201 ),
				"forget clears the component and local readout" );

			check.True( watcher.Due( pulse, 201 ) && !watcher.Due( pulse, 1 ) && !watcher.Due( pulse, 1.99 ) &&
				watcher.Due( pulse, 2 ), "clock rollback waits a full second" );
			check.True( watcher.Due( pulse, 100 ) && !watcher.Due( pulse, 100.99 ), "no catch-up burst" );
			watcher.Forget();
			check.True( !watcher.Due( null, 102 ) && watcher.Due( pulse, 102 ) && !watcher.Due( pulse, 102.99 ),
				"forget cancels a pending retry and rewatch starts fresh" );
			check.True( watcher.Due( null, 103 ) && !watcher.Due( null, 110 ), "unwatch is never retried" );
		}
		finally
		{
			watcher.Forget();
			rig.Dispose();
		}
		return check.Result();
	}
}
