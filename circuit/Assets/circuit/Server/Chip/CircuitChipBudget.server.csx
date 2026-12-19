//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// A per-chip allowance that refills over time (finds, sounds, chat lines): up to
/// <see cref="Rate"/> uses per second, saving up at most one second's worth.
/// </summary>
public sealed class CircuitChipBudget
{
	double tokens;

	/// <summary>
	/// Uses per second (and the most saved up).
	/// </summary>
	public double Rate { get; set; }

	/// <summary>
	/// A full allowance of <paramref name="rate"/> uses per second.
	/// </summary>
	public CircuitChipBudget( double rate )
	{
		Rate = Math.Max( 0, rate );
		tokens = Rate;
	}

	/// <summary>
	/// Whether one use is available now.
	/// </summary>
	public bool CanTake => tokens >= 1;

	/// <summary>
	/// Whether the allowance is full (nothing taken that hasn't refilled).
	/// </summary>
	public bool Full => tokens >= Rate;

	/// <summary>
	/// Adds <paramref name="seconds"/> worth of allowance.
	/// </summary>
	public void Refill( double seconds )
	{
		if ( seconds > 0 && double.IsFinite( seconds ) ) tokens = Math.Min( Rate, tokens + Rate * seconds );
	}

	/// <summary>
	/// Uses one if available. Returns whether it did.
	/// </summary>
	public bool Take()
	{
		if ( tokens < 1 ) return false;

		tokens -= 1;
		return true;
	}
}
