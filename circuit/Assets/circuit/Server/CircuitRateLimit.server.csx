//
// Host only. How often each player has done one kind of Circuit action.
//

/// <summary>
/// A one-second sliding window of one kind of action per player, so a modified client can't make
/// the host spawn or wire every frame.
/// </summary>
public sealed class CircuitRateLimit
{
	/// <summary>
	/// The window length in seconds.
	/// </summary>
	public const double Window = 1;

	readonly Dictionary<Guid, List<double>> times = new();

	/// <summary>
	/// Drops this player's times older than the window (or from a later clock, after a map change),
	/// then records one action at <paramref name="now"/> if it fits under <paramref name="perSecond"/>.
	/// Returns whether it fitted. 0 or less means no limit (and nothing is recorded).
	/// </summary>
	public bool TryUse( Guid player, double now, int perSecond )
	{
		if ( perSecond <= 0 ) return true;

		if ( !times.TryGetValue( player, out var recent ) )
		{
			recent = new List<double>();
			times[player] = recent;
		}

		recent.RemoveAll( t => now - t >= Window || t > now );
		if ( recent.Count >= perSecond ) return false;

		recent.Add( now );
		return true;
	}

	/// <summary>
	/// How many actions of <paramref name="player"/> are on record.
	/// </summary>
	public int Count( Guid player ) => times.TryGetValue( player, out var recent ) ? recent.Count : 0;

	/// <summary>
	/// Forgets every player's actions.
	/// </summary>
	public void Clear() => times.Clear();
}
