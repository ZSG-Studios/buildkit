/// <summary>
/// Sliding windows of when a player started stacks (one minute) and sent stack requests (one second).
/// </summary>
public static class StackRate
{
	/// <summary>
	/// The window length in seconds.
	/// </summary>
	public const float Window = 60f;

	/// <summary>
	/// Drops times older than the window, then says whether one more start at <paramref name="now"/>
	/// fits under <paramref name="perMinute"/> (0 or less: always).
	/// </summary>
	public static bool Allows( List<float> times, float now, int perMinute )
	{
		times.RemoveAll( t => now - t >= Window || t > now );
		return perMinute <= 0 || times.Count < perMinute;
	}

	/// <summary>
	/// Records a start at <paramref name="now"/>.
	/// </summary>
	public static void Record( List<float> times, float now ) => times.Add( now );

	/// <summary>
	/// The request window length in seconds.
	/// </summary>
	public const float RequestWindow = 1f;

	/// <summary>
	/// Drops request times older than <see cref="RequestWindow"/> (or from a later clock, after a map
	/// change), then records one at <paramref name="now"/> if it fits under <paramref name="perSecond"/>.
	/// Returns whether it fitted. A refused request isn't recorded, so the list never holds more than
	/// <paramref name="perSecond"/> times. 0 or less means no limit (and nothing is recorded).
	/// </summary>
	public static bool TryRequest( List<float> times, float now, int perSecond )
	{
		if ( perSecond <= 0 ) return true;

		times.RemoveAll( t => now - t >= RequestWindow || t > now );
		if ( times.Count >= perSecond ) return false;

		times.Add( now );
		return true;
	}
}
