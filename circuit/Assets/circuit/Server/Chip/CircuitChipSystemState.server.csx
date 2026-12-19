//
// Host only. Part of the Chip host.
//

/// <summary>
/// The Chip host's bookkeeping: each live chip's runtime, the chips whose program failed to
/// compile (so they aren't recompiled every input change), the chips just given a program by
/// the tool, and the chips that asked for a reset.
/// </summary>
public sealed class CircuitChipSystemState
{
	/// <summary>
	/// The machine of each running chip.
	/// </summary>
	public Dictionary<CircuitChipComponent, CircuitChipMachine> Machines { get; set; } = new();

	/// <summary>
	/// Chips whose program didn't compile.
	/// </summary>
	public HashSet<CircuitChipComponent> Failed { get; set; } = new();

	/// <summary>
	/// Chips the tool just placed, whose first run isn't a dupe's.
	/// </summary>
	public HashSet<CircuitChipComponent> Fresh { get; set; } = new();

	/// <summary>
	/// Chips that called reset(), restarted on their next tick.
	/// </summary>
	public HashSet<CircuitChipComponent> Resets { get; set; } = new();
}
