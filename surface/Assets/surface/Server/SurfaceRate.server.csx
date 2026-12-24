/// <summary>
/// A sliding one-second window of when a player sent Surface requests.
/// </summary>
public static class SurfaceRate
{
	/// <summary>
	/// The window length in seconds.
	/// </summary>
	public const float Window = 1f;

	/// <summary>
	/// Drops times older than the window (or from a later clock, after a map change), then records one
	/// at <paramref name="now"/> if it fits under <paramref name="perSecond"/> (0 or less: always).
	/// A refused request isn't recorded, so the list stays short under a flood.
	/// </summary>
	public static bool TryRequest( List<float> times, float now, int perSecond )
	{
		if ( perSecond <= 0 ) return true;

		times.RemoveAll( t => now - t >= Window || t > now );
		if ( times.Count >= perSecond ) return false;

		times.Add( now );
		return true;
	}
}
