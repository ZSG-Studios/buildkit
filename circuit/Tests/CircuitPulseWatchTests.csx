/// <summary>Watch one slow Pulse through frequency changes without a rising edge.</summary>
public static class CircuitPulseWatchTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var viewer = Connection.Local;
		var state = CircuitSystem.State();
		var every = Math.Max( 1, CircuitPolicy.Current().ReadoutEveryTicks );
		var clock = CircuitClock.State();
		var previous = clock.Override;
		var now = CircuitClock.Now();
		var prior = state.Watches.TryGetValue( viewer.Id, out var old ) ? old.Target : null;
		try
		{
			clock.Override = () => now;
			var pulse = (CircuitPulseGate)rig.Spawn( "gate.pulse" );
			var other = (CircuitPulseGate)rig.Spawn( "gate.pulse" );
			pulse.Interval = 600;
			other.Interval = 600;
			rig.Feed( pulse, "Run", true );
			rig.Feed( other, "Run", true );
			CircuitSystem.Watch( viewer, pulse );
			rig.Run( every, 0.02f );
			Expect( check, pulse, "0.001667 Hz", "first watch" );
			check.True( !state.Readouts.Contains( pulse ), "initial dirty flag consumed" );

			// Same Run and Out. Neither interval setter flags a port change.
			pulse.Interval = 3600;
			other.Interval = 3600;
			check.True( !state.Readouts.Contains( pulse ), "no port invalidation from interval" );
			rig.Run( every, 0.02f );
			Expect( check, pulse, "0.000278 Hz", "running interval change" );
			check.True( string.IsNullOrEmpty( other.Readout ), "unwatched Pulse stays private" );

			// SendReadout also writes this local property. A duplicate send would overwrite it.
			pulse.Readout = "unchanged";
			rig.Run( every, 0.02f );
			check.Equal( "unchanged", pulse.Readout, "identical text was not resent" );
			rig.Feed( pulse, "Run", false );
			rig.Run( every, 0.02f );
			Expect( check, pulse, "0 Hz", "stopped" );
			rig.Feed( pulse, "Run", true );
			rig.Run( every, 0.02f );
			Expect( check, pulse, "0.000278 Hz", "restarted" );

			CircuitSystem.Watch( viewer, null );
			var last = pulse.Readout;
			pulse.Interval = 600;
			rig.Run( every, 0.02f );
			check.True( pulse.Describe() != last, "source changed after unwatch" );
			check.Equal( last, pulse.Readout, "former watcher receives no update" );
		}
		finally
		{
			CircuitSystem.Watch( viewer, prior );
			clock.Override = previous;
			rig.Dispose();
		}
		return check.Result();
	}

	static void Expect( CircuitCheck check, CircuitPulseGate pulse, string frequency, string phase )
	{
		check.True( !CircuitTestRig.Bool( pulse ), phase + " stays low" );
		check.Equal( frequency, CircuitPulseGate.ReadFrequency( pulse.Readout ), phase + " frequency" );
		check.Equal( pulse.Describe(), pulse.Readout, phase + " delivered description" );
	}
}
