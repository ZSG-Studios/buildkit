/// <summary>
/// The client half of a readout watch, shared by the inspect and wire tools: remembers which
/// component the tool last told the host it watches, and says when to tell it again (the shown
/// component changed and at least <see cref="Interval"/> seconds passed since the last time),
/// so sweeping the crosshair over many components sends a handful of messages, not one per frame.
/// </summary>
public sealed class CircuitWatcher
{
	/// <summary>
	/// The least time between two watch messages, in seconds (the host allows ReadoutWatchesPerSecond).
	/// </summary>
	public const double Interval = 0.15;

	double sentAt = double.NegativeInfinity;

	/// <summary>
	/// The component the host was last told about, or null.
	/// </summary>
	public CircuitComponent Watching { get; set; }

	/// <summary>
	/// Whether to tell the host that <paramref name="shown"/> is watched now, at <paramref name="now"/>.
	/// Records it when so, and forgets the readouts of the old and new component on this machine:
	/// the host sends a fresh one for the new watch, and until then the tools show nothing rather
	/// than values from an earlier watch.
	/// </summary>
	public bool Due( CircuitComponent shown, double now )
	{
		if ( !shown.IsValid() ) shown = null;
		if ( shown == Watching || (now - sentAt < Interval && now >= sentAt) ) return false;

		if ( Watching.IsValid() ) Watching.Readout = null;
		if ( shown is not null ) shown.Readout = null;
		Watching = shown;
		sentAt = now;
		return true;
	}

	/// <summary>
	/// Forgets what was sent, so the next <see cref="Due"/> sends again.
	/// </summary>
	public void Forget()
	{
		Watching = null;
		sentAt = double.NegativeInfinity;
	}
}
