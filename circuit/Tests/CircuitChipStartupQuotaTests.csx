/// <summary>
/// Replays the crowd chip at a fixed clock to check where the run quota stops it.
/// </summary>
public static class CircuitChipStartupQuotaTests
{
	const string BusySource = "@name CrowdBusy\n@persist N Made Offset\nevent tick() {\n"
		+ "if (Made == 0) {\nholoCreate(1)\nholoCreate(2)\nholoCreate(3)\nholoCreate(4)\n"
		+ "holoCreate(5)\nholoCreate(6)\nholoCreate(7)\nholoCreate(8)\nMade = 1\n}\n"
		+ "for (I = 1, 223) { N++ }\nOffset = 10 - Offset\n"
		+ "holoPos(1, entity():pos() + vec(0, 0, 10 + Offset))\n}";

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			check.Equal( 5f, CircuitChipPolicy.Current().TimePerRunMs, "the crowd workload uses the default 5 ms per-run quota" );
			FirstTurn( check, rig, 0, 68, 0.0, 10 );
			// The first check at 68 ops is exactly on time. The next, 64 ops
			// later, stops the first event after creation and 19 increments.
			FirstTurn( check, rig, 68, 132, 19.0 );
			FirstTurn( check, rig, 196, 260, 83.0 );
			FirstTurn( check, rig, 260, 324, 115.0 );
			FirstTurn( check, rig, 452, 516, 211.0 );
			FirstTurn( check, rig, int.MaxValue, 0, 223.0 );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void FirstTurn( CircuitCheck check, CircuitChipTestRig rig, int overAfterOps, int stoppedAtOps, double increments, int line = 15 )
	{
		var chip = rig.Chip( BusySource );
		var machine = CircuitChipSystem.Machine( chip );
		check.True( machine is not null, "the startup program compiled and installed: " + chip.Error );
		if ( machine is null ) return;

		var runtime = machine.Runtime;
		var clock = CircuitClock.State();
		var previous = clock.Override;
		try
		{
			check.Equal( 0, runtime.Quota.TickOps, "the first tick event starts with no charged ops" );
			check.Equal( 0.0, CircuitChipTestRig.Number( chip, "N" ), "startup did not enter the tick loop" );
			check.Equal( 0.0, CircuitChipTestRig.Number( chip, "Made" ), "startup did not run the creation block" );
			check.Equal( 0, runtime.Holograms.Count, "no holograms before the first event" );
			// Two slow runs before this one, so the first check over the limit stops the chip.
			runtime.Quota.SlowRuns = CircuitChipQuota.MaxSlowRuns - 1;
			clock.Override = () => runtime.Quota.TickOps == 0 ? 100.0
				: runtime.Quota.TickOps <= overAfterOps ? 105.0 : 105.25;
			machine.Fire( "tick", null );

			check.Equal( increments, CircuitChipTestRig.Number( chip, "N" ), "completed increments at the driven time boundary" );
			check.Equal( line == 10 ? 0.0 : 1.0, CircuitChipTestRig.Number( chip, "Made" ), "creation block completion" );
			if ( stoppedAtOps > 0 )
			{
				check.Equal( stoppedAtOps, runtime.Quota.TickOps, "time is checked at the next quota boundary" );
				check.Equal( $"Run time quota exceeded (5 ms) (at line {line})", chip.Error, "hard run quota diagnostic" );
				check.True( runtime.Halted, "the timeout halts the chip" );
				check.Equal( 0.0, CircuitChipTestRig.Number( chip, "Offset" ), "the first turn stopped before movement" );
				check.Equal( 0, runtime.Holograms.Count, "halt releases the holograms" );
			}
			else
			{
				check.True( !runtime.Halted, "exactly 5 ms is within the run quota" );
				check.Equal( 10.0, CircuitChipTestRig.Number( chip, "Offset" ), "the first turn reached movement" );
				check.Equal( 8, runtime.Holograms.Count, "the completed first turn keeps all eight holograms" );
				// control35A chip 6. The next event skips creation. The charge at 384
				// stops round 191 before its increment, preserving turn one's offset.
				if ( !machine.EndTick( 0.015f ) )
				{
					check.True( false, "first event should roll over: " + chip.Error );
					return;
				}
				check.Equal( 548, runtime.Quota.LastTickOps, "first event charges carried forward" );
				clock.Override = () => runtime.Quota.TickOps == 0 ? 100.0
					: runtime.Quota.TickOps <= 320 ? 105.0 : 105.25;
				machine.Fire( "tick", null );
				check.Equal( 384, runtime.Quota.TickOps, "second event stops on its sixth time check" );
				check.Equal( 413.0, CircuitChipTestRig.Number( chip, "N" ), "second event retained exactly 190 more increments" );
				check.Equal( 1.0, CircuitChipTestRig.Number( chip, "Made" ), "creation flag retained" );
				check.Equal( 10.0, CircuitChipTestRig.Number( chip, "Offset" ), "movement did not run again" );
				check.True( runtime.Halted, "second event timeout halted the chip" );
				check.Equal( "Run time quota exceeded (5 ms) (at line 15)", chip.Error, "second event diagnostic" );
				check.Equal( 0, runtime.Holograms.Count, "second event halt released all eight holograms" );
			}
		}
		finally
		{
			clock.Override = previous;
			if ( chip.IsValid() && !chip.GameObject.IsDestroyed ) chip.GameObject.Enabled = false;
		}
	}
}
