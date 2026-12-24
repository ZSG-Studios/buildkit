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
	/// Returns the library captured in the same script generation as the program cache. A script reload drops
	/// it with every compiled callback; the canary notices, and all are built again.
	/// </summary>
	[SkipHotload] public Func<CircuitChipFunctions> LibraryForGeneration { get; set; }

	/// <summary>
	/// A program that is never run. When its capture stops answering, scripts were reloaded.
	/// </summary>
	public CircuitChipCompiled Canary { get; set; }

	/// <summary>
	/// Chips to compile again from their saved source after a script reload.
	/// </summary>
	public HashSet<CircuitChipComponent> Stale { get; set; } = new();

	/// <summary>
	/// Chips that were placed or programmed here, not pasted or loaded.
	/// </summary>
	public HashSet<CircuitChipComponent> Placed { get; set; } = new();

	/// <summary>
	/// Placed chips waiting to be tried again after a script reload, so they don't count as pasted.
	/// </summary>
	public HashSet<CircuitChipComponent> Unpasted { get; set; } = new();

	/// <summary>
	/// Chips recovered after a script reload (lifetime), for tests and diagnostics.
	/// </summary>
	public long Recovered { get; set; }

	/// <summary>
	/// Times every chip was marked stale at once.
	/// </summary>
	public long Invalidations { get; set; }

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
	/// The owners with chips waiting this tick, in turn order (filled and emptied by each pass).
	/// </summary>
	public List<Guid> TurnOwners { get; set; } = new();

	/// <summary>
	/// The turn order across owners: each step starts with the owner after the last one served, so
	/// no owner waits more than one round. An owner stays while their chips keep asking for turns.
	/// </summary>
	public CircuitOwnerRing Ring { get; set; } = new();

	/// <summary>
	/// CPU time each owner's chips used this tick, in milliseconds.
	/// </summary>
	public Dictionary<Guid, double> OwnerSpent { get; set; } = new();

	/// <summary>
	/// The chip lane (CircuitChipPolicy.ServerTimePerTickMs): every chip run from one Circuit step to
	/// the next (turns, input runs, chat runs, starts). Opened when a step's first chip work begins.
	/// </summary>
	public CircuitTickBudget Chips { get; set; } = new CircuitTickBudget { Name = "chips" };

	/// <summary>
	/// The lane chips' 'removed' events share (CircuitChipPolicy.RemovedEventMsPerTick), opened with
	/// <see cref="Chips"/>.
	/// </summary>
	public CircuitTickBudget RemovedEvents { get; set; } = new CircuitTickBudget { Name = "removed_events" };

	/// <summary>
	/// 'removed' events that ran (lifetime).
	/// </summary>
	public long RemovedRun { get; set; }

	/// <summary>
	/// 'removed' events skipped because <see cref="RemovedEvents"/> was spent (lifetime).
	/// </summary>
	public long RemovedSkipped { get; set; }

	/// <summary>
	/// The Circuit tick <see cref="OwnerSpent"/>, <see cref="Chips"/> and <see cref="RemovedEvents"/> count.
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

	/// <summary>
	/// Chips that came alive (pasted, duplicated or loaded) whose program waits to compile and start:
	/// their owner's compile rate (CompilesPerSecond) or chip time was spent. Retried on later ticks.
	/// </summary>
	public HashSet<CircuitChipComponent> Loads { get; set; } = new();

	/// <summary>
	/// How many times the player list was read, for tests and diagnostics.
	/// </summary>
	public long PlayerScans { get; set; }

	/// <summary>
	/// Emptied turn lists kept for reuse, so an owner's list can be dropped every tick (a player who
	/// leaves leaves nothing behind) without allocating.
	/// </summary>
	public Stack<List<CircuitChipMachine>> SpareTurns { get; set; } = new();

	/// <summary>
	/// Chat lines held for a chip's next turn because its owner's or the server's chip time was spent.
	/// </summary>
	public long ChatsHeld { get; set; }
}
