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

	/// <summary>
	/// How many hologram models each player's chips loaded in the Circuit tick <see cref="ModelLoadsAt"/>.
	/// </summary>
	public Dictionary<Guid, int> ModelLoads { get; set; } = new();

	/// <summary>
	/// The Circuit tick (CircuitSystemState.Tick) <see cref="ModelLoads"/> counts.
	/// </summary>
	public long ModelLoadsAt { get; set; } = -1;

	/// <summary>
	/// How many hologram models all chips loaded in the Circuit tick <see cref="ModelLoadsAt"/>.
	/// </summary>
	public int ModelLoadsTotal { get; set; }

	/// <summary>
	/// How many holograms each owner's chips have together (kept as holograms come and go).
	/// </summary>
	public Dictionary<Guid, int> HologramsByOwner { get; set; } = new();

	/// <summary>
	/// How many holograms all chips have together.
	/// </summary>
	public int HologramsTotal { get; set; }

	/// <summary>
	/// The chips waiting for a turn this tick, by owner (rebuilt every tick, lists reused).
	/// </summary>
	public Dictionary<Guid, List<CircuitChipMachine>> Turns { get; set; } = new();

	/// <summary>
	/// The owners with chips waiting this tick, in the order they first asked.
	/// </summary>
	public List<Guid> TurnOwners { get; set; } = new();

	/// <summary>
	/// Rotates which owner gets the first turn, tick by tick.
	/// </summary>
	public int OwnerCursor { get; set; }

	/// <summary>
	/// CPU time each owner's chips used this tick, in milliseconds.
	/// </summary>
	public Dictionary<Guid, double> OwnerSpent { get; set; } = new();

	/// <summary>
	/// CPU time all chips used this tick, in milliseconds.
	/// </summary>
	public double ServerSpent { get; set; }

	/// <summary>
	/// The Circuit tick <see cref="OwnerSpent"/> and <see cref="ServerSpent"/> count.
	/// </summary>
	public long SpentAt { get; set; } = -1;

	/// <summary>
	/// Chip turns given and skipped (waiting for a later tick) since the host started, for tests and diagnostics.
	/// </summary>
	public long TurnsRun { get; set; }

	/// <summary>
	/// Chip turns that had to wait for a later tick because a time budget was spent.
	/// </summary>
	public long TurnsWaited { get; set; }

	/// <summary>
	/// How many chat lines each speaker sent to chips in the last second.
	/// </summary>
	public CircuitRateLimit ChatSpeakers { get; set; } = new();

	/// <summary>
	/// Compiled programs by their exact bundle (source and includes), oldest first in <see cref="CacheOrder"/>.
	/// </summary>
	public Dictionary<string, CircuitChipCompiled> Cache { get; set; } = new( StringComparer.Ordinal );

	/// <summary>
	/// The keys of <see cref="Cache"/>, oldest first.
	/// </summary>
	public Queue<string> CacheOrder { get; set; } = new();

	/// <summary>
	/// Compiles that ran (not served from the cache), for tests and diagnostics.
	/// </summary>
	public long Compiles { get; set; }
}
