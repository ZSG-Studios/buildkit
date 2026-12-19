/// <summary>
/// Time gates, driven by host ticks of a known length: timer counts and holds, pulse fires one
/// tick per interval, delay replays changes in order after its delay.
/// </summary>
public static class CircuitTimeGateTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var timer = rig.Spawn( "gate.timer" );
			check.True( timer.Thinks, "timer thinks every tick" );
			rig.Run( 10, 0.1f );
			check.Near( 0, (float)CircuitTestRig.Number( timer, "Elapsed" ), 0.0001f, "timer waits for Run" );
			rig.Feed( timer, "Run", true );
			rig.Run( 10, 0.1f );
			check.Near( 1, (float)CircuitTestRig.Number( timer, "Elapsed" ), 0.001f, "timer counts seconds while running" );
			rig.Feed( timer, "Run", false );
			rig.Run( 5, 0.1f );
			check.Near( 1, (float)CircuitTestRig.Number( timer, "Elapsed" ), 0.001f, "timer holds when stopped" );
			rig.Feed( timer, "Reset", true );
			check.Near( 0, (float)CircuitTestRig.Number( timer, "Elapsed" ), 0.0001f, "reset clears at once" );

			var pulse = (CircuitPulseGate)rig.Spawn( "gate.pulse" );
			pulse.Interval = 0.5f;
			rig.Feed( pulse, "Run", true );
			var pulses = 0;
			for ( var i = 0; i < 20; i++ )
			{
				CircuitSystem.Step( 0.1f );
				if ( CircuitTestRig.Bool( pulse ) ) pulses++;
			}

			check.Equal( 4, pulses, "pulse fires every 0.5 s over 2 s" );
			rig.Feed( pulse, "Run", false );
			CircuitSystem.Step( 0.1f );
			check.True( !CircuitTestRig.Bool( pulse ), "pulse stops with Run" );
			pulse.Interval = 0;
			check.Equal( CircuitPulseGate.MinInterval, pulse.Interval, "interval can't go below one tick" );

			var delay = (CircuitDelayGate)rig.Spawn( "gate.delay" );
			delay.Seconds = 0.3f;
			rig.Feed( delay, "In", 5.0 );
			rig.Feed( delay, "In", 6.0 );
			check.Equal( 0.0, CircuitTestRig.Number( delay ), "delay holds the change back" );
			rig.Run( 2, 0.1f );
			check.Equal( 0.0, CircuitTestRig.Number( delay ), "still waiting before the delay" );
			rig.Run( 1, 0.1f );
			check.Equal( 6.0, CircuitTestRig.Number( delay ), "both changes arrive after the delay, last one wins" );
			check.Equal( 0, delay.Pending, "nothing left waiting" );

			delay.Seconds = 0;
			rig.Feed( delay, "In", 8.0 );
			check.Equal( 8.0, CircuitTestRig.Number( delay ), "zero delay passes at once" );
			delay.Seconds = 1000;
			check.Equal( 60f, delay.Seconds, "delay is clamped to 60 s" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
