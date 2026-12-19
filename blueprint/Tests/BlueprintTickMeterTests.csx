//
// Generated from shared/addon-tests/TickMeterTests.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Test-only: lives in Blueprint's Tests folder, which is never published.
//

/// <summary>
/// BlueprintTickMeter on a driven clock: it times each tick, counts ticks over 8 ms and over the
/// fixed interval, reports percentiles, and spots a catch-up step (one starting less than half an
/// interval after the previous), on which a Bulk or Removal lane runs nothing.
/// </summary>
public static class BlueprintTickMeterTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var now = new double[] { 100 };
		var clock = BlueprintClock.State();
		var meter = BlueprintTickMeter.State();
		BlueprintTickMeter.Clear();
		clock.Override = () => now[0];
		try
		{
			check.True( !BlueprintTickMeter.BeginTick( 20 ), "the first step is never a catch-up" );
			check.True( meter.InTick, "a tick is open between BeginTick and EndTick" );
			now[0] += 5;
			BlueprintTickMeter.EndTick();
			check.True( !meter.InTick, "and closed at EndTick" );
			check.Equal( 5.0, meter.LastMs, "a 5 ms tick" );

			now[0] = 120;
			check.True( !BlueprintTickMeter.BeginTick( 20 ), "a step one interval later is normal" );
			now[0] += 9;
			BlueprintTickMeter.EndTick();
			check.Equal( 1, meter.Over8, "9 ms is over 8" );

			now[0] = 130;
			check.True( !BlueprintTickMeter.BeginTick( 20 ), "a step exactly half an interval later is normal" );
			BlueprintTickMeter.EndTick();

			// The engine runs a second step 4 ms after the last one started: a catch-up.
			now[0] = 134;
			var catchUp = BlueprintTickMeter.BeginTick( 20 );
			check.True( catchUp, "a step under half an interval later is a catch-up" );
			check.Equal( 1L, meter.CatchUps, "counted" );
			var lane = new BlueprintTickBudget { Name = "bulk" };
			lane.Begin( 1, catchUp );
			check.True( !lane.Has(), "a Bulk or Removal lane runs nothing on a catch-up step" );
			now[0] += 25;
			BlueprintTickMeter.EndTick();
			check.Equal( 1, meter.Over20, "25 ms is over the 20 ms interval" );
			check.Equal( 2, meter.Over8, "and over 8" );

			// Tests that drive ticks directly turn detection off.
			meter.DetectCatchUp = false;
			now[0] += 1;
			check.True( !BlueprintTickMeter.BeginTick( 20 ), "no catch-up while detection is off" );
			BlueprintTickMeter.EndTick();
			meter.DetectCatchUp = true;

			check.Equal( 5L, meter.Ticks, "five ticks" );
			check.Equal( 39.0, meter.TotalMs, "39 ms in all" );
			check.Equal( 25.0, meter.MaxMs, "the slowest" );
			check.Equal( 25.0, BlueprintTickMeter.P( 100 ), "P(100) is the slowest" );
			check.Equal( 5.0, BlueprintTickMeter.P( 50 ), "P(50) is the middle (0, 0, 5, 9, 25)" );
			check.Equal( 0.0, BlueprintTickMeter.P( 0 ), "P(0) is the fastest" );

			// The ring keeps the last 512 ticks.
			for ( var i = 0; i < 600; i++ )
			{
				now[0] += 20;
				BlueprintTickMeter.BeginTick( 20 );
				now[0] += 1;
				BlueprintTickMeter.EndTick();
			}
			check.Equal( 1.0, BlueprintTickMeter.P( 100 ), "old ticks leave the ring" );
			check.Equal( 25.0, meter.MaxMs, "the lifetime max stays" );
		}
		finally
		{
			clock.Override = null;
			BlueprintTickMeter.Clear();
		}
		check.True( clock.Override is null && meter.Ticks == 0 && meter.LastStepAt == 0 && !meter.InTick, "the meter and clock are back to normal" );
		return check.Result();
	}
}
