//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// One chip's work accounting, like Expression 2's: the ops and CPU time spent this tick (each
/// with a hard cap that stops the chip at once), and the debt built up by ticks over the soft
/// averages (which stops the chip once it passes the burst allowance).
/// </summary>
public sealed class CircuitChipQuota
{
	System.Diagnostics.Stopwatch watch;
	double spentMs;
	int countdown = CheckEvery;

	/// <summary>
	/// How many ops pass between CPU time checks.
	/// </summary>
	public const int CheckEvery = 64;

	/// <summary>
	/// Ops spent in the current tick.
	/// </summary>
	public int TickOps { get; set; }

	/// <summary>
	/// Ops spent in the last finished tick.
	/// </summary>
	public int LastTickOps { get; set; }

	/// <summary>
	/// CPU time used in the last finished tick, in milliseconds.
	/// </summary>
	public double LastTickMs { get; set; }

	/// <summary>
	/// Ops debt: how far past the soft average the chip has run, summed over ticks.
	/// </summary>
	public double OpsDebt { get; set; }

	/// <summary>
	/// CPU time debt in milliseconds.
	/// </summary>
	public double TimeDebt { get; set; }

	/// <summary>
	/// CPU time used so far this tick, in milliseconds.
	/// </summary>
	public double TickMs => spentMs + (watch is null ? 0 : watch.Elapsed.TotalMilliseconds);

	/// <summary>
	/// Starts timing an execution (a fresh stopwatch each time: Stopwatch.Reset isn't available to scripts).
	/// </summary>
	public void Start() => watch = System.Diagnostics.Stopwatch.StartNew();

	/// <summary>
	/// Stops timing an execution.
	/// </summary>
	public void Stop()
	{
		if ( watch is null ) return;

		spentMs += watch.Elapsed.TotalMilliseconds;
		watch = null;
	}

	/// <summary>
	/// Spends <paramref name="ops"/>. Returns why the chip must stop (a hard cap was passed), or null.
	/// </summary>
	public string Spend( int ops, CircuitChipPolicy policy )
	{
		TickOps += ops;
		if ( TickOps > policy.OpsPerTick ) return $"Tick quota exceeded ({policy.OpsPerTick} ops)";

		countdown -= ops;
		if ( countdown > 0 ) return null;

		countdown = CheckEvery;
		return TickMs > policy.TimePerTickMs ? $"Tick CPU quota exceeded ({policy.TimePerTickMs:0.##} ms)" : null;
	}

	/// <summary>
	/// Closes the current tick: adds its overrun to the debts and starts a fresh tick. Returns why
	/// the chip must stop (a debt passed its burst allowance), or null.
	/// </summary>
	public string EndTick( CircuitChipPolicy policy )
	{
		LastTickOps = TickOps;
		LastTickMs = TickMs;

		OpsDebt = Math.Max( 0, OpsDebt + TickOps - policy.SoftOpsPerTick );
		TimeDebt = Math.Max( 0, TimeDebt + LastTickMs - policy.SoftTimePerTickMs );

		TickOps = 0;
		countdown = CheckEvery;
		spentMs = 0;
		if ( watch is not null ) watch = System.Diagnostics.Stopwatch.StartNew();

		if ( OpsDebt > policy.OpsBurst ) return $"Soft quota exceeded (more than {policy.SoftOpsPerTick} ops per tick for too long)";
		if ( TimeDebt > policy.TimeBurstMs ) return $"Soft CPU quota exceeded (more than {policy.SoftTimePerTickMs:0.##} ms per tick for too long)";
		return null;
	}
}
