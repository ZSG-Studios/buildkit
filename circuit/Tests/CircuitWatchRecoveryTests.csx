/// <summary>Unwatch and unchanged aim recover after exhausting the real readout admission window.</summary>
public static class CircuitWatchRecoveryTests
{
	public static string Run()
	{
		var viewer = Connection.Local;
		if ( !Networking.IsHost || viewer is null || !viewer.IsHost || Connection.All.Count() != 1 )
			return "requires disposable solo host";
		var limit = CircuitPolicy.Current().ReadoutWatchesPerSecond;
		if ( limit <= 0 ) return "watch recovery requires the configured positive rate quota";

		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var prior = Target( viewer );
		var rate = CircuitLimits.Watches();
		try
		{
			var first = (CircuitPulseGate)rig.Spawn( "gate.pulse" );
			var filler = rig.Spawn( "gate.not" );
			var other = (CircuitPulseGate)rig.Spawn( "gate.pulse" );
			first.Interval = 600f;
			other.Interval = 3600f;
			rig.Feed( first, "Run", true );
			rig.Feed( other, "Run", true );
			first.RunThink( 0.02f );
			other.RunThink( 0.02f );

			Fill( check, viewer, first, filler, limit );
			CircuitSystem.SendReadouts();
			var before = first.Readout;
			check.Equal( "0.001667 Hz", CircuitPulseGate.ReadFrequency( before ), "last allowed watch delivered" );

			// Both stock tools send Watch(null) directly on disable, even inside the window.
			CircuitLimits.Watch( viewer, null );
			check.True( Target( viewer ) is null, "a full rate window cannot block unwatch" );
			check.Equal( limit, rate.Count( viewer.Id ), "unwatch does not add an admission charge" );
			first.Interval = 3600f;
			first.RunThink( 0.02f );
			check.True( first.Describe() != before, "old Pulse has new text to deliver" );
			CircuitSystem.SendReadouts();
			check.Equal( before, first.Readout, "stopped watch delivers no further changes" );

			Fill( check, viewer, first, filler, limit );
			var watcher = new CircuitWatcher();
			check.True( watcher.Due( first, 0 ), "client starts on the last admitted target" );
			CircuitLimits.Watch( viewer, watcher.Watching );
			CircuitSystem.SendReadouts();
			var changeAt = CircuitWatcher.Interval + 0.01;
			check.True( watcher.Due( other, changeAt ), "client sends a switch while saturated" );
			CircuitLimits.Watch( viewer, watcher.Watching );
			CircuitSystem.SendReadouts();
			check.True( Target( viewer ) != other && string.IsNullOrEmpty( other.Readout ),
				"hot switch is refused and delivers nothing from the new target" );
			check.Equal( limit, rate.Count( viewer.Id ), "rejection does not extend the window" );

			// Expire the actual recorded host slots through their existing clocked prune API.
			// The next request still goes through Watch with the original quota and real clock.
			rate.Prune( Time.NowDouble + CircuitRateLimit.Window + 0.01 );
			check.Equal( 0, rate.Count( viewer.Id ), "expired host slots allow a retry" );
			var sent = false;
			var step = CircuitWatcher.Interval + 0.01;
			for ( var time = changeAt + CircuitRateLimit.Window; time <= changeAt + 3; time += step )
			{
				if ( !watcher.Due( other, time ) ) continue;
				sent = true;
				CircuitLimits.Watch( viewer, watcher.Watching );
				CircuitSystem.SendReadouts();
				if ( Target( viewer ) == other ) break;
			}
			check.True( sent && Target( viewer ) == other, "unchanged aim retries and acquires after the rate window" );
			check.Equal( "0.000278 Hz", CircuitPulseGate.ReadFrequency( other.Readout ), "recovered watch delivers the new Pulse rate" );
		}
		finally
		{
			CircuitSystem.Watch( viewer, prior );
			rate.Clear();
			rig.Dispose();
		}
		return check.Result();
	}

	static CircuitComponent Target( Connection viewer ) =>
		CircuitSystem.State().Watches.TryGetValue( viewer.Id, out var watch ) ? watch.Target : null;

	static void Fill( CircuitCheck check, Connection viewer, CircuitComponent first, CircuitComponent filler, int limit )
	{
		CircuitSystem.Watch( viewer, null );
		var rate = CircuitLimits.Watches();
		rate.Clear();
		for ( var i = 0; i < limit; i++ )
			CircuitLimits.Watch( viewer, (limit - i) % 2 == 1 ? first : filler );
		check.True( Target( viewer ) == first && rate.Count( viewer.Id ) == limit &&
			!rate.Fits( viewer.Id, Time.NowDouble, limit ), "the final admitted watch occupies the last slot" );
	}
}
