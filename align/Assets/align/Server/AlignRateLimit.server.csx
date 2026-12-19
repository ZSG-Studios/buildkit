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

	readonly Dictionary<Guid, List<float>> times = new();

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
	/// </summary>
	public int Prune( HashSet<Guid> connected )
	{
		var gone = times.Keys.Where( id => !connected.Contains( id ) ).ToList();
		foreach ( var id in gone )
		{
			times.Remove( id );
		}

		return gone.Count;
	}

	/// <summary>
	/// Forgets every player's requests.
	/// </summary>
	public void Clear() => times.Clear();
}
