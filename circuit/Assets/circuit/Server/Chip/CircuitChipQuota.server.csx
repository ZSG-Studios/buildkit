//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// One chip's work accounting, like Expression 2's: the ops spent this tick (a hard cap that
/// stops the chip at once), the wall-clock time of the current run (a hard cap with headroom,
/// measured per run so a busy tick of many short runs doesn't add up), and the debt built up by
/// ticks over the soft averages (which stops the chip once it passes the burst allowance).
/// </summary>
public sealed class CircuitChipQuota
{
	// Runs are timed on Circuit's one host clock (CircuitClock): a run's time is the difference
	// between two readings, so timing a run allocates nothing.
	double runStart = -1;
	double spentMs;
	int countdown = CheckEvery;

	/// <summary>
	/// How many ops pass between time checks.
	/// </summary>
	public const int CheckEvery = 64;

	// Number of complete two-op iterations with no possible clock read or hard failure.
	// The iteration reaching a clock checkpoint must charge its two ops individually.
	public int UncheckedPairs( CircuitChipPolicy policy )
	{
		var cap = policy.OpsPerTick;
		if ( TickOps >= cap ) return 0;
		return Math.Min( countdown - 1, cap - TickOps ) / 2;
	}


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
	/// Time taken by the current run so far, in milliseconds (0 between runs).
	/// </summary>
	public double RunMs => runStart < 0 ? 0 : CircuitClock.Now() - runStart;

	/// <summary>
	/// CPU time used so far this tick (every run together), in milliseconds.
	/// </summary>
	public double TickMs => spentMs + RunMs;

	/// <summary>
	/// Starts timing a run.
	/// </summary>
	public void Start()
	{
		runStart = CircuitClock.Now();
		countdown = CheckEvery;
	}

	/// <summary>
	/// Stops timing a run, adding its time to the tick.
	/// </summary>
	public void Stop()
	{
		if ( runStart < 0 ) return;

		spentMs += CircuitClock.Now() - runStart;
		runStart = -1;
	}

	/// <summary>
	/// Takes over <paramref name="old"/>'s debts (a scripted reset() keeps them, so resetting every
	/// tick can't wipe the soft quota; only the tool's reset or a new program starts clean).
	/// </summary>
	public void Carry( CircuitChipQuota old )
	{
		if ( old is null ) return;

		OpsDebt = old.OpsDebt;
		TimeDebt = old.TimeDebt;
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
		return RunMs > policy.TimePerRunMs ? $"Run time quota exceeded ({policy.TimePerRunMs:0.##} ms)" : null;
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
		if ( runStart >= 0 ) runStart = CircuitClock.Now();

		if ( OpsDebt > policy.OpsBurst ) return $"Soft quota exceeded (more than {policy.SoftOpsPerTick} ops per tick for too long)";
		if ( TimeDebt > policy.TimeBurstMs ) return $"Soft CPU quota exceeded (more than {policy.SoftTimePerTickMs:0.##} ms per tick for too long)";
		return null;
	}
}
