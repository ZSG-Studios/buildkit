/// <summary>
/// Wire watches the component shown in its sheet. A rate-limited first request can leave
/// the target without a readout. Retry only while waiting for that first answer.
/// </summary>
public sealed class CircuitWatcher
{
	/// <summary>
	/// The least time between two watch messages, in seconds (the host allows ReadoutWatchesPerSecond).
	/// </summary>
	public const double Interval = 0.15;

	const double RetrySeconds = 1;
	double sentAt = double.NegativeInfinity;
	bool awaiting;

	/// <summary>
	/// The component the host was last told about, or null.
	/// </summary>
	public CircuitComponent Watching { get; set; }

	/// <summary>
	/// Whether to tell the host that <paramref name="shown"/> is watched now, at <paramref name="now"/>.
	/// Records it when so, and forgets the readouts of the old and new component on this machine:
	/// the host sends a fresh one for the new watch, and until then Wire shows nothing rather
	/// than values from an earlier watch.
	/// </summary>
	public bool Due( CircuitComponent shown, double now )
	{
		if ( !double.IsFinite( now ) ) return false;
		if ( !shown.IsValid() ) shown = null;
		if ( shown == Watching )
		{
			if ( !awaiting || shown is null ) return false;
			if ( shown.Readout is not null )
			{
				awaiting = false;
				return false;
			}
			// A clock reset starts a fresh wait. Never send a burst to catch up.
			if ( now < sentAt ) sentAt = now;
			if ( now < sentAt + RetrySeconds ) return false;
			sentAt = now;
			return true;
		}
		if ( now - sentAt < Interval && now >= sentAt ) return false;

		if ( Watching.IsValid() ) Watching.Readout = null;
		if ( shown is not null ) shown.Readout = null;
		Watching = shown;
		awaiting = shown is not null;
		sentAt = now;
		return true;
	}

	/// <summary>
	/// Forgets what was sent, so the next <see cref="Due"/> sends again.
	/// </summary>
	public void Forget()
	{
		if ( Watching.IsValid() ) Watching.Readout = null;
		Watching = null;
		awaiting = false;
		sentAt = double.NegativeInfinity;
	}
}
