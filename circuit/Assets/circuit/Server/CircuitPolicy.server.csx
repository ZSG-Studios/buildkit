//
// Host only. Circuit's limits. Permissive in Sandbox; DarkRP Next (or a server addon) changes the
// values on CircuitPolicy.Current() at startup.
//

/// <summary>
/// Circuit's limits on the host.
/// </summary>
public sealed class CircuitPolicySettings
{
	/// <summary>
	/// How many times one component may evaluate in one tick. A feedback loop (a NOT gate wired
	/// into itself, say) runs this many steps per tick and carries on next tick instead of hanging.
	/// </summary>
	public int MaxEvaluationsPerTick { get; set; } = 4;

	/// <summary>
	/// How many evaluations all components together may run in one tick. The rest wait a tick.
	/// At about 23 µs an evaluation, 4000 is roughly 90 ms; <see cref="MaxWorkMsPerTick"/> is the
	/// time ceiling. 0: nothing evaluates (everything waits).
	/// </summary>
	public int MaxWorkPerTick { get; set; } = 4000;

	/// <summary>
	/// How many evaluations one owner's components together may run in one tick. The queue is
	/// worked one component per owner in turn, so a busy owner can't hold up everyone else's gates;
	/// an owner past this waits for next tick. 0 or less: no limit (only MaxWorkPerTick).
	/// </summary>
	public int MaxWorkPerOwnerPerTick { get; set; } = 2000;

	/// <summary>
	/// How many milliseconds of host time all components' evaluations together may take in one tick,
	/// timed as they run (chips are left out: they have their own time budgets). Once spent, queued components evaluate next
	/// tick, owners still served in turn. 0 or less: no time limit.
	/// </summary>
	public float MaxWorkMsPerTick { get; set; } = 20;

	/// <summary>
	/// How many milliseconds of host time one owner's evaluations may take in one tick. An owner past
	/// it waits for next tick while the others carry on. 0 or less: no time limit per owner.
	/// </summary>
	public float MaxWorkMsPerOwnerPerTick { get; set; } = 8;

	/// <summary>
	/// How many components (wireless radios) may be tuned to one channel at once. One past it stays
	/// silent (it neither sends nor hears) until a member leaves. 0 or less: no limit.
	/// </summary>
	public int MaxMembersPerChannel { get; set; } = 64;

	/// <summary>
	/// How many wires may feed one component.
	/// </summary>
	public int MaxWiresPerComponent { get; set; } = 64;

	/// <summary>
	/// How often (in ticks) changed readouts are sent to the players watching them.
	/// </summary>
	public int ReadoutEveryTicks { get; set; } = 5;

	/// <summary>
	/// The longest readout sent to a watching player, in characters (longer ones are cut).
	/// 0 or less: no limit.
	/// </summary>
	public int MaxReadoutChars { get; set; } = 256;

	/// <summary>
	/// How many times per second one player may change which component they watch (the inspect
	/// and wire tools ask while they aim). 0 or less: no limit.
	/// </summary>
	public int ReadoutWatchesPerSecond { get; set; } = 10;

	/// <summary>
	/// How many live components the sliced sweep checks per tick for dead wires and changed owners.
	/// Wires are also checked when they deliver, so the sweep only tidies up: at 64 a 20,000-component
	/// server is swept every ~310 ticks (about 6 s). Each check re-reads the owner (about 4 µs in a
	/// script), so this sets the sweep's cost per tick (about 0.25 ms). It also finds new stock Sandbox
	/// links on native outputs, which are then re-sent every tick. 0 or less: every component every tick.
	/// </summary>
	public int PruneComponentsPerTick { get; set; } = 64;

	/// <summary>
	/// How many Circuit components one player may own at once. Placing past it is refused; one that
	/// arrives past it any other way (a paste, a dupe, a save) stays inert, neither evaluating nor
	/// thinking, until the player has room. 0 or less: no limit.
	/// </summary>
	public int MaxComponentsPerPlayer { get; set; } = 1000;

	/// <summary>
	/// How many live Circuit components the whole server may have. Placing past it is refused; one
	/// that arrives past it any other way stays inert until there is room. 0 or less: no limit.
	/// </summary>
	public int MaxComponentsTotal { get; set; }

	/// <summary>
	/// How many wires may feed one player's components together (each wire is two networked link
	/// objects). Checked when a player wires; pasted wires aren't refused but count. 0 or less: no limit.
	/// </summary>
	public int MaxWiresPerPlayer { get; set; } = 2000;

	/// <summary>
	/// How many components one player may place per second. 0 or less: no limit.
	/// </summary>
	public int SpawnsPerSecond { get; set; } = 10;

	/// <summary>
	/// How many wires one player may make per second. 0 or less: no limit.
	/// </summary>
	public int LinksPerSecond { get; set; } = 30;

	/// <summary>
	/// The caps on what components do to the world (force, range, mass, sound…).
	/// </summary>
	public CircuitComponentLimits Components { get; set; } = new();

	/// <summary>
	/// Puts every limit back to its default, the component caps included.
	/// </summary>
	public void Reset()
	{
		var fresh = new CircuitPolicySettings();
		MaxEvaluationsPerTick = fresh.MaxEvaluationsPerTick;
		MaxWorkPerTick = fresh.MaxWorkPerTick;
		MaxWorkPerOwnerPerTick = fresh.MaxWorkPerOwnerPerTick;
		MaxWorkMsPerTick = fresh.MaxWorkMsPerTick;
		MaxWorkMsPerOwnerPerTick = fresh.MaxWorkMsPerOwnerPerTick;
		MaxMembersPerChannel = fresh.MaxMembersPerChannel;
		MaxWiresPerComponent = fresh.MaxWiresPerComponent;
		ReadoutEveryTicks = fresh.ReadoutEveryTicks;
		MaxReadoutChars = fresh.MaxReadoutChars;
		ReadoutWatchesPerSecond = fresh.ReadoutWatchesPerSecond;
		PruneComponentsPerTick = fresh.PruneComponentsPerTick;
		MaxComponentsPerPlayer = fresh.MaxComponentsPerPlayer;
		MaxComponentsTotal = fresh.MaxComponentsTotal;
		MaxWiresPerPlayer = fresh.MaxWiresPerPlayer;
		SpawnsPerSecond = fresh.SpawnsPerSecond;
		LinksPerSecond = fresh.LinksPerSecond;
		Components ??= new CircuitComponentLimits();
		Components.Reset();
	}
}

/// <summary>
/// Where host code reads Circuit's limits.
/// </summary>
public static class CircuitPolicy
{
	static readonly CircuitPolicySettings current = new();

	/// <summary>
	/// The limits in force. Change the values, not the object.
	/// </summary>
	public static CircuitPolicySettings Current() => current;
}
