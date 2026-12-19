//
// Host only. How often each player has done one kind of Circuit action.
//

/// <summary>
/// A one-second sliding window of one kind of action per player, so a modified client can't make
/// the host spawn or wire every frame. A player whose actions have all left the window is
/// forgotten (at most once per window), so players who left don't stay on record.
/// </summary>
public sealed class CircuitRateLimit
{
	/// <summary>
	/// The window length in seconds.
	/// </summary>
	public const double Window = 1;

	readonly Dictionary<Guid, List<double>> times = new();
	double prunedAt = double.NegativeInfinity;

	/// <summary>
	/// Drops this player's times older than the window (or from a later clock, after a map change),
	/// then records one action at <paramref name="now"/> if it fits under <paramref name="perSecond"/>.
	/// Returns whether it fitted. 0 or less means no limit (and nothing is recorded).
	/// </summary>
	public bool TryUse( Guid player, double now, int perSecond )
	{
		if ( now - prunedAt >= Window || now < prunedAt ) Prune( now );
		if ( perSecond <= 0 ) return true;

		if ( !times.TryGetValue( player, out var recent ) )
		{
			recent = new List<double>();
			times[player] = recent;
		}

		recent.RemoveAll( t => Stale( t, now ) );
		if ( recent.Count >= perSecond ) return false;

		recent.Add( now );
		return true;
	}

	/// <summary>
	/// Whether one more action of <paramref name="player"/> at <paramref name="now"/> would fit under
	/// <paramref name="perSecond"/>, without recording it (so two windows can be checked before either is used).
	/// </summary>
	public bool Fits( Guid player, double now, int perSecond )
	{
		if ( perSecond <= 0 || !times.TryGetValue( player, out var recent ) ) return true;

		var live = 0;
		foreach ( var time in recent )
		{
			if ( !Stale( time, now ) ) live++;
		}

		return live < perSecond;
	}

	/// <summary>
	/// Forgets every player whose actions have all left the window at <paramref name="now"/>.
	/// Returns how many were forgotten.
	/// </summary>
	public int Prune( double now )
	{
		prunedAt = now;

		var gone = new List<Guid>();
		foreach ( var entry in times )
		{
			entry.Value.RemoveAll( t => Stale( t, now ) );
			if ( entry.Value.Count == 0 ) gone.Add( entry.Key );
		}

		foreach ( var player in gone ) times.Remove( player );
		return gone.Count;
	}

	/// <summary>
	/// How many actions of <paramref name="player"/> are on record.
	/// </summary>
	public int Count( Guid player ) => times.TryGetValue( player, out var recent ) ? recent.Count : 0;

	/// <summary>
	/// How many players are on record.
	/// </summary>
	public int Players => times.Count;

	/// <summary>
	/// Forgets every player's actions.
	/// </summary>
	public void Clear()
	{
		times.Clear();
		prunedAt = double.NegativeInfinity;
	}

	static bool Stale( double time, double now ) => now - time >= Window || time > now;
}
