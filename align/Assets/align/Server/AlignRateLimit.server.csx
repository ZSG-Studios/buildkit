/// <summary>
/// Host only. A one-second sliding window of each player's Align requests (picks, averages and
/// actions), so a modified client can't make the host solve and move things every frame.
/// </summary>
public sealed class AlignRateLimit
{
	/// <summary>
	/// The window length in seconds.
	/// </summary>
	public const float Window = 1f;

	/// <summary>
	/// How often, in seconds, the host looks for players who left (<see cref="PruneDue"/>).
	/// </summary>
	public const float PruneInterval = 5f;

	readonly Dictionary<Guid, List<float>> times = new();
	float lastPrune = float.NaN;

	/// <summary>
	/// Whether it is time to look for players who left: the first call, then once every
	/// <paramref name="interval"/> seconds (or at once if the clock went back, after a map change).
	/// Returns true at most once per interval, and records <paramref name="now"/> when it does.
	/// </summary>
	public bool PruneDue( float now, float interval )
	{
		if ( !float.IsNaN( lastPrune ) && now >= lastPrune && now - lastPrune < interval ) return false;

		lastPrune = now;
		return true;
	}

	/// <summary>
	/// Drops this player's times older than the window (or from a later clock, after a map change),
	/// then records one request at <paramref name="now"/> if it fits under <paramref name="perSecond"/>.
	/// Returns whether it fitted. 0 or less means no limit (and nothing is recorded).
	/// </summary>
	public bool TryUse( Guid player, float now, int perSecond )
	{
		if ( perSecond <= 0 ) return true;

		if ( !times.TryGetValue( player, out var recent ) )
		{
			recent = new List<float>();
			times[player] = recent;
		}

		recent.RemoveAll( t => now - t >= Window || t > now );
		if ( recent.Count >= perSecond ) return false;

		recent.Add( now );
		return true;
	}

	/// <summary>
	/// How many requests of <paramref name="player"/> are on record.
	/// </summary>
	public int Count( Guid player ) => times.TryGetValue( player, out var recent ) ? recent.Count : 0;

	/// <summary>
	/// How many players have requests on record.
	/// </summary>
	public int Players => times.Count;

	/// <summary>
	/// Forgets every player whose id isn't in <paramref name="connected"/>. Returns how many were forgotten.
	/// A null or empty set is read as "unknown" and forgets nobody.
	/// </summary>
	public int Prune( HashSet<Guid> connected )
	{
		if ( connected is null || connected.Count == 0 ) return 0;

		var gone = times.Keys.Where( id => !connected.Contains( id ) ).ToList();
		foreach ( var id in gone )
		{
			times.Remove( id );
		}

		return gone.Count;
	}

	/// <summary>
	/// Forgets every player's requests, and when it last looked for players who left.
	/// </summary>
	public void Clear()
	{
		times.Clear();
		lastPrune = float.NaN;
	}
}
