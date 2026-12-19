/// <summary>
/// A per-component send allowance: up to <c>rate</c> sends at once, refilled at <c>rate</c> a
/// second. Lamps and indicators use it, so a few quick changes (a button press and release) show
/// at once while a value changing every tick is held to the rate.
/// </summary>
public sealed class CircuitSendBucket
{
	double tokens = -1;
	double filledAt;

	/// <summary>
	/// Takes one send at <paramref name="now"/> if the allowance has one; <paramref name="rate"/> 0
	/// or less means no limit. Returns whether the send may go.
	/// </summary>
	public bool Take( double now, int rate )
	{
		if ( rate <= 0 ) return true;

		if ( tokens < 0 || now < filledAt )
		{
			tokens = rate;
			filledAt = now;
		}
		else
		{
			tokens = Math.Min( rate, tokens + (now - filledAt) * rate );
			filledAt = now;
		}

		if ( tokens < 1 ) return false;

		tokens -= 1;
		return true;
	}
}
