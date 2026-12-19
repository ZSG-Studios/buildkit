//
// Host only. Chip library: timers and time.
//

/// <summary>
/// Timer functions, Expression 2 style: interval(Ms) runs the main body once after Ms
/// milliseconds (call it again each run to keep going) with clk() true; timer(Name, Ms) does the
/// same with clk(Name) true; runOnTick(1) runs it every tick with tickClk() true. Times are
/// clamped to 10 ms … 3 hours. Also curtime(), realtime() and tickInterval().
/// </summary>
public static class CircuitChipTimerLib
{
	/// <summary>
	/// The shortest interval or timer, in milliseconds.
	/// </summary>
	public const double MinMs = 10;

	/// <summary>
	/// The longest interval or timer, in milliseconds.
	/// </summary>
	public const double MaxMs = 3 * 3600 * 1000;

	/// <summary>
	/// Adds the timer functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "interval", "n", "", ( r, a ) => { r.IntervalLeft = Seconds( (double)a[0] ); return null; } );
		t.Fn( "clk", "", "n", ( r, a ) => CircuitChipValues.Bool( r.Clk ) );
		t.Fn( "clk", "s", "n", ( r, a ) => CircuitChipValues.Bool( r.ClkName == (string)a[0] ) );
		t.Fn( "clkName", "", "s", ( r, a ) => r.ClkName ?? "" );
		t.Fn( "timer", "sn", "", ( r, a ) => Start( r, (string)a[0], (double)a[1] ) );
		t.Fn( "stoptimer", "s", "", ( r, a ) => { r.Timers.Remove( (string)a[0] ); return null; } );
		t.Fn( "stopAllTimers", "", "", ( r, a ) => { r.Timers.Clear(); r.IntervalLeft = -1; return null; } );
		t.Fn( "timerRunning", "s", "n", ( r, a ) => CircuitChipValues.Bool( r.Timers.ContainsKey( (string)a[0] ) ) );
		t.Fn( "runOnTick", "n", "", ( r, a ) => { r.RunOnTick = (double)a[0] != 0; return null; } );
		t.Fn( "tickClk", "", "n", ( r, a ) => CircuitChipValues.Bool( r.TickClk ) );
		t.Fn( "curtime", "", "n", ( r, a ) => (double)Time.Now );
		t.Fn( "realtime", "", "n", ( r, a ) => (double)RealTime.Now );
		t.Fn( "tickInterval", "", "n", ( r, a ) => r.TickDelta >= 0 ? r.TickDelta : (double)Time.Delta );
	}

	/// <summary>
	/// <paramref name="ms"/> milliseconds as seconds, clamped to <see cref="MinMs"/>…<see cref="MaxMs"/>.
	/// </summary>
	public static double Seconds( double ms )
	{
		if ( !double.IsFinite( ms ) ) ms = MinMs;
		return Math.Clamp( ms, MinMs, MaxMs ) / 1000;
	}

	static object Start( CircuitChipRuntime runtime, string name, double ms )
	{
		name = CircuitChipCoreLib.Cut( name, 64 );
		if ( !runtime.Timers.ContainsKey( name ) && runtime.Timers.Count >= runtime.Policy.MaxTimers ) runtime.Fail( $"Too many timers (at most {runtime.Policy.MaxTimers})" );

		runtime.Timers[name] = Seconds( ms );
		return null;
	}
}
