//
// Host only. A token bucket: it fills at a rate up to a capacity, and each transfer spends from it.
//

/// <summary>
/// A token bucket measured in characters, refilled from the time passed.
/// </summary>
public sealed class BlueprintRate
{
	double tokens;
	double last = double.NaN;

	/// <summary>
	/// The characters that may go now.
	/// </summary>
	public double Tokens => tokens;

	/// <summary>
	/// Fills the bucket for the time since the last refill at <paramref name="rate"/> characters per
	/// second, up to <paramref name="capacity"/>. The first refill starts it full.
	/// </summary>
	public void Refill( double now, double rate, double capacity )
	{
		if ( double.IsNaN( last ) )
		{
			tokens = capacity;
			last = now;
			return;
		}

		var elapsed = Math.Max( 0.0, now - last );
		last = now;
		tokens = Math.Min( capacity, tokens + elapsed * rate );
	}

	/// <summary>
	/// Spends <paramref name="amount"/> if the bucket holds that much. Returns whether it did.
	/// </summary>
	public bool TrySpend( double amount )
	{
		if ( tokens < amount ) return false;

		tokens -= amount;
		return true;
	}

	/// <summary>
	/// Starts over: the next refill fills the bucket.
	/// </summary>
	public void Reset()
	{
		tokens = 0;
		last = double.NaN;
	}
}
