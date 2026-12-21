/// <summary>Count real wire edges while Pulse runs, stops high, and starts a new period.</summary>
public static class CircuitPulseCadenceTests
{
	const float TickSeconds = 0.02f;
	const int TicksPerSecond = 50;

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var clock = CircuitClock.State();
		var previous = clock.Override;
		var now = CircuitClock.Now();
		try
		{
			clock.Override = () => now;
			var pulse = (CircuitPulseGate)rig.Spawn( "gate.pulse" );
			var counter = rig.Spawn( "gate.counter" );
			pulse.Interval = TickSeconds;
			check.Equal( null, rig.Wire( pulse, "Out", counter, "Increment" ), "Pulse is wired to Counter" );

			rig.Feed( pulse, "Run", true );
			CheckSecond( check, rig, pulse, counter, 0 );
			check.True( CircuitTestRig.Bool( pulse ), "stop begins immediately after a high tick" );
			check.True( Math.Abs( pulse.EffectiveHz - 25.0 ) < 0.001, "20 ms requested at 50 ticks/s reports 25 Hz" );

			rig.Feed( pulse, "Run", false );
			for ( var tick = 0; tick < 7; tick++ )
			{
				rig.Run( 1, TickSeconds );
				check.True( !CircuitTestRig.Bool( pulse ) && counter.Input( "Increment" )?.IsOn == false,
					$"stop tick {tick + 1} is low at both ends" );
				check.Equal( 25.0, CircuitTestRig.Number( counter, "Count" ), "no Counter edges while stopped" );
			}

			rig.Feed( pulse, "Run", true );
			CheckSecond( check, rig, pulse, counter, 25 );
			check.True( Math.Abs( pulse.EffectiveHz - 25.0 ) < 0.001, "restart restores the same effective cadence" );
		}
		finally
		{
			clock.Override = previous;
			rig.Dispose();
		}
		return check.Result();
	}

	static void CheckSecond( CircuitCheck check, CircuitTestRig rig, CircuitPulseGate pulse, CircuitComponent counter, int startingCount )
	{
		for ( var tick = 1; tick <= TicksPerSecond; tick++ )
		{
			rig.Run( 1, TickSeconds );
			var high = tick % 2 == 0;
			var title = $"starting count {startingCount}, tick {tick}";
			check.Equal( high, CircuitTestRig.Bool( pulse ), title + " pulse state" );
			check.Equal( high, counter.Input( "Increment" )?.IsOn, title + " wired state" );
			check.Equal( (double)(startingCount + tick / 2), CircuitTestRig.Number( counter, "Count" ), title + " Counter edges" );
		}
	}
}
