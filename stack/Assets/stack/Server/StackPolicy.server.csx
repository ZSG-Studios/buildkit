/// <summary>
/// Stack's limits, decided on the host. Permissive defaults for Sandbox; a host game (DarkRP Next)
/// replaces the values through <see cref="StackServerHost.Policy"/>. A value of 0 or less means no limit.
/// </summary>
public sealed class StackPolicy
{
	/// <summary>
	/// The most copies one stack may place.
	/// </summary>
	public int MaxPerStack { get; set; } = 50;

	/// <summary>
	/// The most stacked copies one player may have in the world at once.
	/// </summary>
	public int MaxTotalProps { get; set; } = 500;

	/// <summary>
	/// How many stacks one player may start in any 60 seconds.
	/// </summary>
	public int MaxStacksPerMinute { get; set; } = 30;

	/// <summary>
	/// How many copies each queued stack places per fixed update. At least 1 is always placed.
	/// </summary>
	public int SpawnsPerTick { get; set; } = 4;

	/// <summary>
	/// Puts every limit back to its default.
	/// </summary>
	public void Reset()
	{
		MaxPerStack = 50;
		MaxTotalProps = 500;
		MaxStacksPerMinute = 30;
		SpawnsPerTick = 4;
	}
}
