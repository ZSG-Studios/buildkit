/// <summary>Player Filters as a value: the Filter output is the filter's own object, and any part can ask it.</summary>
public static class CircuitFilters
{
	/// <summary>
	/// Whether <paramref name="filter"/> lets <paramref name="candidate"/> through. Host only. False without
	/// a working filter, so a removed one never opens anything.
	/// </summary>
	public static bool Passes( GameObject filter, GameObject candidate )
	{
		if ( !Networking.IsHost || !filter.IsValid() || filter.IsDestroyed || !candidate.IsValid() || candidate.IsDestroyed ) return false;
		var part = filter.GetComponent<CircuitComponent>();
		return part.IsValid() && part.Active && part.FilterPasses( candidate );
	}
}
