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
	/// The most stacked copies all players together may have in the world at once (0: no limit).
	/// Copies of players who left still count.
	/// </summary>
	public int MaxTotalPropsServer { get; set; } = 0;

	/// <summary>
	/// How many stacks one player may start in any 60 seconds.
	/// </summary>
	public int MaxStacksPerMinute { get; set; } = 30;

	/// <summary>
	/// How many stack requests one player may send in any second, refused ones included. Checked
	/// before anything else, so a flood of requests costs the host almost nothing.
	/// </summary>
	public int MaxRequestsPerSecond { get; set; } = 10;

	/// <summary>
	/// How many copies each queued stack places per fixed update, at most (at least 1).
	/// </summary>
	public int SpawnsPerTick { get; set; } = 4;

	/// <summary>
	/// How many copies all queued stacks together place per fixed update (0: no limit). Shared
	/// round-robin: each tick starts with the stack after the last one served, so every stack gets
	/// its turn; a stack that gets nothing this tick waits for the next.
	/// </summary>
	public int SpawnsPerTickTotal { get; set; } = 32;

	/// <summary>
	/// Puts every limit back to its default.
	/// </summary>
	public void Reset()
	{
		MaxPerStack = 50;
		MaxTotalProps = 500;
		MaxTotalPropsServer = 0;
		MaxStacksPerMinute = 30;
		MaxRequestsPerSecond = 10;
		SpawnsPerTick = 4;
		SpawnsPerTickTotal = 32;
	}
}
