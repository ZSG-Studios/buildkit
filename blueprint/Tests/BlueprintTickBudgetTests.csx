//
// Generated from shared/addon-tests/TickBudgetTests.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Test-only: lives in Blueprint's Tests folder, which is never published.
//

/// <summary>
/// BlueprintTickBudget on a driven clock: the first item of a window always runs, later items only
/// while time is left, so a window never spends more than its limit plus its largest item; work done
/// between ticks carries into the next window (at most one limit); a catch-up window runs nothing;
/// 0 means no limit.
/// </summary>
public static class BlueprintTickBudgetTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var now = new double[] { 1000 };
		var clock = BlueprintClock.State();
		clock.Override = () => now[0];
		try
		{
			var budget = new BlueprintTickBudget { Name = "test" };
			check.Equal( 1000.0, BlueprintClock.Now(), "the clock reads the override" );

			// Items of 1.5 ms in a 2 ms window: two run, the window goes over by less than one item.
			budget.Begin( 2, false );
			check.True( budget.Has(), "a fresh window admits its first item" );
			var ran = 0;
			while ( budget.Has() && ran < 100 )
			{
				var mark = budget.Mark();
				now[0] += 1.5;
				budget.Charge( mark );
				ran++;
			}
			check.Equal( 2, ran, "two 1.5 ms items fit a 2 ms window" );
			check.Equal( 2, budget.Items, "both charged" );
			check.Equal( 3.0, budget.Spent, "3 ms spent" );
			check.Equal( 1.5, budget.LargestItemMs, "the largest item" );
			check.True( budget.Within( 0 ), "spent stays within limit + largest item" );
			check.Equal( 1.0, budget.OverMsTotal, "the overshoot is recorded" );

			// One item larger than the whole window still runs, alone.
			budget.Begin( 1, false );
			check.True( budget.Has(), "the first item is admitted even when it is big" );
			var big = budget.Mark();
			now[0] += 5;
			budget.Charge( big );
			check.True( !budget.Has(), "nothing after it" );
			check.True( budget.Within( 0 ), "limit + largest item still holds" );
			check.Equal( 4.0, budget.OverMsTotal, "the largest overshoot is kept" );

			// Work between ticks carries into the next window.
			budget.ChargeOutside( 0.5 );
			check.Equal( 0.5, budget.Pending, "RPC work waits for the next window" );
			budget.Begin( 2, false );
			check.Equal( 0.5, budget.Spent, "and is spent first" );
			check.Equal( 0.0, budget.Pending, "the carry is used up" );
			check.True( budget.Has(), "time is left" );

			// At most one full limit carries, and a window that starts full admits nothing.
			budget.ChargeOutside( 10 );
			check.Equal( 2.0, budget.Pending, "the carry is capped at one limit" );
			budget.Begin( 2, false );
			check.True( !budget.Has(), "a window filled by carry-over admits nothing" );
			budget.Begin( 2, false );
			check.True( budget.Has(), "the window after it is fresh" );
			budget.ChargeOutside( -3 );
			check.Equal( 0.0, budget.Pending, "a negative charge is ignored" );

			// A catch-up window runs nothing.
			budget.Begin( 2, true );
			check.True( budget.Skipped && !budget.Has(), "a skipped window admits nothing" );

			// No limit.
			budget.Begin( 0, false );
			for ( var i = 0; i < 50; i++ )
			{
				var mark = budget.Mark();
				now[0] += 1;
				budget.Charge( mark );
			}
			check.True( budget.Has(), "0 means no limit" );
			check.True( budget.Within( 0 ), "and Within holds" );
			budget.ChargeOutside( 4 );
			check.Equal( 0.0, budget.Pending, "nothing carries without a limit" );

			// The clock never runs backwards into a negative charge.
			budget.Begin( 2, false );
			var late = budget.Mark();
			now[0] -= 10;
			budget.Charge( late );
			check.Equal( 0.0, budget.Spent, "a clock step back charges 0" );

			check.Equal( 8L, budget.Windows, "every Begin opens a window" );
			budget.Clear();
			check.True( budget.Windows == 0 && budget.Spent == 0 && budget.Name == "test", "Clear starts the lane over and keeps its name" );
		}
		finally
		{
			clock.Override = null;
		}
		check.True( clock.Override is null, "the override is cleared" );
		check.True( BlueprintClock.Now() > 0, "the real clock runs again" );
		return check.Result();
	}
}
