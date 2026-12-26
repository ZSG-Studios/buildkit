/// <summary>Exercise the displayed rate and fractional cadence through a real Pulse-to-Counter wire.</summary>
public static class CircuitPulseRateTests
{
	const float Tick = 0.02f;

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
			var run = pulse.Ports.FindInput( "Run" );
			var output = pulse.Ports.FindOutput( "Out" );
			var interval = pulse.Ports.FindInput( "Interval" );
			check.True( pulse.Ports.Inputs.Count == 2 && run?.Type == CircuitType.Bool && interval is { IsSetting: true, Type: CircuitType.Number } &&
				pulse.Ports.Outputs.Count == 1 && output?.Type == CircuitType.Bool && output.Native,
				"Pulse has bool Run, its Interval setting input and native bool Out" );
			Rate( check, pulse, "0 Hz", "new stopped Pulse" );
			check.Equal( null, rig.Wire( pulse, "Out", counter, "Increment" ), "Pulse is wired to Counter" );

			pulse.Interval = Tick;
			rig.Feed( pulse, "Run", true );
			CheckWindow( check, rig, pulse, counter, 50, 25, "clamped one-second run" );
			Rate( check, pulse, "25 Hz", "20 ms request clamps to 25 Hz" );
			check.True( CircuitTestRig.Bool( pulse ), "stop begins on a high tick" );
			rig.Feed( pulse, "Run", false );
			rig.Run( 1, Tick );
			check.True( !CircuitTestRig.Bool( pulse ) && counter.Input( "Increment" )?.IsOn == false,
				"stop clears both ends of the wire" );
			check.Equal( 25.0, CircuitTestRig.Number( counter, "Count" ), "stop adds no edge" );
			Rate( check, pulse, "0 Hz", "stopped rate clears" );

			rig.Feed( pulse, "Run", true );
			rig.Run( 1, Tick );
			check.True( !CircuitTestRig.Bool( pulse ), "restart begins a fresh period" );
			check.Equal( 25.0, CircuitTestRig.Number( counter, "Count" ), "restart first tick adds no edge" );
			CheckWindow( check, rig, pulse, counter, 49, 25, "restarted one-second run" );
			Rate( check, pulse, "25 Hz", "restart restores the effective rate" );

			rig.Feed( pulse, "Run", false );
			rig.Run( 1, Tick );
			pulse.Interval = 0.04005f;
			rig.Feed( pulse, "Run", true );
			// Over eight seconds 199 requested periods fit. Rounding every early edge to
			// the tick boundary would instead emit 200 edges at a 40 ms period.
			CheckWindow( check, rig, pulse, counter, 400, 199, "fractional period over eight seconds" );

			rig.Feed( pulse, "Run", false );
			rig.Run( 1, Tick );
			pulse.Interval = 3600f;
			rig.Feed( pulse, "Run", true );
			CheckWindow( check, rig, pulse, counter, 1, 0, "one-hour period does not fire immediately" );
			check.True( Math.Abs( pulse.EffectiveHz - 1.0 / 3600.0 ) < 0.000000001, "one-hour reciprocal rate" );
			Rate( check, pulse, "0.000278 Hz", "one-hour rate stays distinguishable from zero" );

			rig.Feed( pulse, "Run", false );
			rig.Run( 1, Tick );
			check.Equal( 0.0, pulse.EffectiveHz, "effective rate returns to zero on stop" );
			Rate( check, pulse, "0 Hz", "stopped slow rate clears" );
		}
		finally
		{
			clock.Override = previous;
			rig.Dispose();
		}
		return check.Result();
	}

	static void CheckWindow( CircuitCheck check, CircuitTestRig rig, CircuitPulseGate pulse, CircuitComponent counter,
		int ticks, int expectedEdges, string name )
	{
		var start = CircuitTestRig.Number( counter, "Count" );
		var wasHigh = CircuitTestRig.Bool( pulse );
		var highTicks = 0;
		for ( var tick = 1; tick <= ticks; tick++ )
		{
			rig.Run( 1, Tick );
			var high = CircuitTestRig.Bool( pulse );
			check.True( !high || !wasHigh, $"{name} tick {tick} has at least one low tick between pulses" );
			check.Equal( high, counter.Input( "Increment" )?.IsOn, $"{name} tick {tick} wire agrees" );
			if ( high ) highTicks++;
			wasHigh = high;
		}
		check.Equal( expectedEdges, highTicks, name + " Pulse high ticks" );
		check.Equal( (double)expectedEdges, CircuitTestRig.Number( counter, "Count" ) - start, name + " Counter edges" );
	}

	static void Rate( CircuitCheck check, CircuitPulseGate pulse, string expected, string what )
	{
		check.Equal( expected, CircuitPulseGate.ReadFrequency( pulse.Describe() ), what );
	}
}
