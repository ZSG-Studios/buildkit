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
	/// How many copies all queued stacks together place per fixed update (0: no limit), a cap on the
	/// network creates of one step. Shared by owner in turn: each step starts with the owner after the
	/// last one served, so every player gets a turn; one who gets nothing this step waits for the next.
	/// </summary>
	public int SpawnsPerTickTotal { get; set; } = 16;

	/// <summary>
	/// Milliseconds of host time all queued stacks together may spend placing copies per fixed update
	/// (0 or less: no limit). The first copy of a step always goes, later ones only while time is left,
	/// so a step spends at most this plus one copy (about 0.3 ms). Catch-up steps place nothing.
	/// </summary>
	public double CopyMsPerTick { get; set; } = 0.75;

	/// <summary>
	/// Milliseconds of host time per fixed update for removing the copies of undone big stacks (0 or
	/// less: no limit). The undo itself draws from the same window. Catch-up steps remove nothing.
	/// </summary>
	public double RemovalMsPerTick { get; set; } = 0.25;

	/// <summary>
	/// The most objects removed per fixed update, counting each copy's weld and no-collide children
	/// (0 or less: no cap). Bounds the network destroys of one step, which the time budget can't see.
	/// </summary>
	public int RemoveObjectsPerTick { get; set; } = 64;

	/// <summary>
	/// An undone stack with at most this many copies left is removed at once; a bigger one is handed to
	/// the removal queue and goes over the next few steps, newest copy first.
	/// </summary>
	public int ImmediateRoots { get; set; } = 8;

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
		SpawnsPerTickTotal = 16;
		CopyMsPerTick = 0.75;
		RemovalMsPerTick = 0.25;
		RemoveObjectsPerTick = 64;
		ImmediateRoots = 8;
	}
}
