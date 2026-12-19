/// <summary>
/// Asks for a second press before the chip editor throws work away: New, opening a file or sample,
/// copying a chip's program over unsaved changes, and Delete (always). The first press is refused
/// (the caller shows a notice); the same action again within <see cref="Window"/> seconds goes ahead.
/// </summary>
public sealed class CircuitChipDiscardGuard
{
	string asked;
	double askedAt = double.NegativeInfinity;

	/// <summary>
	/// How long, in seconds, the second press may come after the first.
	/// </summary>
	public const double Window = 3;

	/// <summary>
	/// Whether <paramref name="action"/> may go ahead at <paramref name="now"/>. Without
	/// <paramref name="always"/> it may at once when <paramref name="current"/> equals
	/// <paramref name="saved"/> (nothing unsaved); otherwise only when the same action was refused
	/// less than <see cref="Window"/> seconds ago.
	/// </summary>
	public bool Allow( string action, string current, string saved, double now, bool always )
	{
		if ( !always && (current ?? "") == (saved ?? "") )
		{
			asked = null;
			return true;
		}

		if ( asked == action && now >= askedAt && now - askedAt <= Window )
		{
			asked = null;
			return true;
		}

		asked = action;
		askedAt = now;
		return false;
	}

	/// <summary>
	/// Forgets a pending first press.
	/// </summary>
	public void Clear() => asked = null;
}
