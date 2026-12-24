/// <summary>A one second sliding window of each player's requests.</summary>
public static class SignRate
{
	static readonly Dictionary<Guid, List<float>> times = new();

	/// <summary>
	/// Records one request at <paramref name="now"/> if it fits under <paramref name="perSecond"/>.
	/// A refused request isn't recorded, so a list never grows past the limit.
	/// </summary>
	public static bool TryRequest( Guid player, float now, int perSecond )
	{
		if ( perSecond <= 0 ) return true;
		if ( !times.TryGetValue( player, out var list ) ) times[player] = list = new List<float>();

		list.RemoveAll( t => now - t >= 1f || t > now );
		if ( list.Count >= perSecond ) return false;
		list.Add( now );
		return true;
	}

	public static void Clear() => times.Clear();
}
