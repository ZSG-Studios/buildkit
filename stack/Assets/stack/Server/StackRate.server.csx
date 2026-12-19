/// <summary>
/// A sliding one-minute window of when a player started stacks.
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
}
