/// <summary>
/// The timer library: clk() and clk(name) during timed runs, clkName, stoptimer, stopAllTimers,
/// timerRunning, the timer cap, the shortest interval, tickClk, and the clocks.
/// </summary>
public static class CircuitChipTimerLibTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			var clocked = rig.Chip( "@persist Clks Named Other:string\nif (first()) { interval(30)\ntimer(\"a\", 50) }\nif (clk()) { Clks++ }\nif (clk(\"a\")) { Named++\nOther = clkName() }" );
			rig.Run( 2, 0.02f );
			check.Equal( 1.0, CircuitChipTestRig.Number( clocked, "Clks" ), "clk() is true for the interval run" );
			check.Equal( 0.0, CircuitChipTestRig.Number( clocked, "Named" ), "the timer hasn't fired yet" );
			rig.Run( 2, 0.02f );
			check.Equal( 1.0, CircuitChipTestRig.Number( clocked, "Named" ), "clk(name) is true for its timer" );
			check.Equal( "a", CircuitChipTestRig.Text( clocked, "Other" ), "clkName names it" );
			check.Equal( 1.0, CircuitChipTestRig.Number( clocked, "Clks" ), "an interval isn't repeated unless renewed" );

			var stopped = rig.Chip( "@persist Fired Running\nif (first()) { timer(\"a\", 20)\ntimer(\"b\", 20)\nstoptimer(\"a\")\nRunning = timerRunning(\"b\") * 10 + timerRunning(\"a\") }\nif (clk(\"a\") | clk(\"b\")) { Fired++ }" );
			check.Equal( 10.0, CircuitChipTestRig.Number( stopped, "Running" ), "timerRunning" );
			rig.Run( 3, 0.02f );
			check.Equal( 1.0, CircuitChipTestRig.Number( stopped, "Fired" ), "a stopped timer never fires" );

			var all = rig.Chip( "@persist Fired\nif (first()) { timer(\"a\", 20)\ninterval(20)\nstopAllTimers() }\nif (clk() | clk(\"a\")) { Fired++ }" );
			rig.Run( 3, 0.02f );
			check.Equal( 0.0, CircuitChipTestRig.Number( all, "Fired" ), "stopAllTimers stops timers and the interval" );

			policy.MaxTimers = 3;
			var many = rig.Chip( "for (I = 1, 5) { timer(\"t\" + I, 1000) }" );
			check.True( CircuitChipTestRig.Error( many ).Contains( "timers" ), "too many timers halts: " + CircuitChipTestRig.Error( many ) );
			var renamed = rig.Chip( "for (I = 1, 5) { timer(\"same\", 1000) }" );
			check.Equal( "", CircuitChipTestRig.Error( renamed ), "restarting one timer is fine" );
			policy.Reset();

			var quick = rig.Chip( "@persist Fired\nif (first()) { interval(0) }\nif (clk()) { Fired++ }" );
			rig.Run( 1, 0.005f );
			check.Equal( 0.0, CircuitChipTestRig.Number( quick, "Fired" ), "intervals are at least 10 ms" );
			rig.Run( 1, 0.01f );
			check.Equal( 1.0, CircuitChipTestRig.Number( quick, "Fired" ), "and then fire" );

			var ticking = rig.Chip( "@persist TickRuns Main Delta\nif (first()) { runOnTick(1) }\nMain++\nif (tickClk()) { TickRuns++\nDelta = tickInterval() }" );
			rig.Run( 2, 0.025f );
			check.Equal( 2.0, CircuitChipTestRig.Number( ticking, "TickRuns" ), "tickClk is true for tick runs" );
			check.Equal( 3.0, CircuitChipTestRig.Number( ticking, "Main" ), "the first run isn't a tick run" );
			check.Near( 0.025f, (float)CircuitChipTestRig.Number( ticking, "Delta" ), 0.0001f, "tickInterval is the tick length" );
			rig.Chip( "@persist R\nrunOnTick(0)" );

			check.Near( Time.Now, (float)rig.Num( "curtime()" ), 0.5f, "curtime" );
			check.True( rig.Num( "realtime()" ) > 0, "realtime" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
