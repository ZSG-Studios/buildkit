/// <summary>
/// Asks for a second press before the chip editor throws work away: New, opening a file or sample,
/// copying a chip's program over unsaved changes, and Delete (always). The first press is refused
/// (the caller shows a notice); the same action again within <see cref="Window"/> seconds goes ahead.
/// </summary>
public sealed class CircuitChipDiscardGuard
{
	string asked;
	string draft;
	double askedAt = double.NegativeInfinity;

	/// <summary>
	/// How long, in seconds, the second press may come after the first.
	/// </summary>
	public const double Window = 3;

	/// <summary>
	/// Whether <paramref name="action"/> may go ahead at <paramref name="now"/>. Without
	/// <paramref name="always"/> it may at once when <paramref name="current"/> equals
	/// <paramref name="saved"/> (nothing unsaved); otherwise only when the same action on the same draft was refused
	/// at most <see cref="Window"/> seconds ago.
	/// </summary>
	public bool Allow( string action, string current, string saved, double now, bool always )
	{
		if ( !always && (current ?? "") == (saved ?? "") )
		{
			Clear();
			return true;
		}

		if ( asked is not null && asked == action && draft == current && now >= askedAt && now - askedAt <= Window )
		{
			Clear();
			return true;
		}

		asked = action;
		draft = current;
		askedAt = now;
		return false;
	}

	/// <summary>
	/// Forgets a pending first press.
	/// </summary>
	public void Clear()
	{
		asked = null;
		draft = null;
	}
}
