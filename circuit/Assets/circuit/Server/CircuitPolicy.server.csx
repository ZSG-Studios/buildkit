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
	/// A guard behind the time lane: at about 23 µs an evaluation, 4000 is roughly 90 ms, so
	/// <see cref="MaxWorkMsPerTick"/> is the real ceiling. 0: nothing evaluates (everything waits).
	/// </summary>
	public int MaxWorkPerTick { get; set; } = 4000;

	/// <summary>
	/// How many evaluations one owner's components together may run in one tick. The queue is
	/// worked one component per owner in turn, so a busy owner can't hold up everyone else's gates;
	/// an owner past this waits for next tick. 0 or less: no limit (only MaxWorkPerTick).
	/// </summary>
	public int MaxWorkPerOwnerPerTick { get; set; } = 2000;

	/// <summary>
	/// Circuit's gate lane: how many milliseconds of host time all components' evaluations (and the
	/// tidy-up sweeps) together may take in one fixed step, timed as they run (chips are left out:
	/// they have their own time budgets). The first evaluation of a step always runs, later ones only
	/// while time is left, so a step spends at most this plus one evaluation (about 0.023 ms). Once
	/// spent, queued components evaluate next step, owners still served in turn where they left off.
	/// Evaluations between steps have their own bound (MaxWorkMsBetweenSteps) and are charged to the
	/// next step's window, at most one full limit. Part of Buildkit's 8 ms total. 0 or less: no time limit.
	/// </summary>
	public float MaxWorkMsPerTick { get; set; } = 2;

	/// <summary>
	/// How many milliseconds of host time evaluations may take between two steps: the chain a player's
	/// action, a stock Sandbox input or a paste sets off settles at once up to this, and the rest waits
	/// for the next step. The time is also charged to the next step's gate lane (at most one full
	/// MaxWorkMsPerTick), so a busy frame is followed by a lighter step. Larger than the lane so a few
	/// slow first evaluations don't make a button press wait a step. 0 or less: no time limit.
	/// </summary>
	public float MaxWorkMsBetweenSteps { get; set; } = 8;

	/// <summary>
	/// How many milliseconds of host time one owner's evaluations may take in one step. An owner past
	/// it waits for next step while the others carry on. Between steps only MaxWorkMsBetweenSteps
	/// applies (a player's own action settles at once). 0 or less: no time limit per owner.
	/// </summary>
	public float MaxWorkMsPerOwnerPerTick { get; set; } = 1;

	/// <summary>
	/// Circuit's removal lane: how many milliseconds per fixed step the removal queue may spend
	/// destroying big batches (a chip's holograms when it halts, resets or is removed). Skipped on
	/// catch-up steps. 0 or less: no time limit (the object cap still applies).
	/// </summary>
	public float RemovalMsPerTick { get; set; } = 0.5f;

	/// <summary>
	/// The most objects the removal queue destroys in one fixed step, counting descendants and
	/// ManualLink partners (the first root of a step always goes). It bounds the network destroys the
	/// time lane can't see: a destroy's real work lands at the start of the next frame. 0 or less: no cap.
	/// </summary>
	public int RemoveObjectsPerTick { get; set; } = 64;

	/// <summary>
	/// The most objects Circuit destroys in one call; a bigger batch (a chip's holograms) goes to the
	/// removal queue instead, and so does every hologram a chip deletes past this many in one tick.
	/// </summary>
	public int ImmediateRoots { get; set; } = 8;

	/// <summary>
	/// Circuit's grouping lane: how many milliseconds per fixed step ensuring group pairs (at most
	/// one ManualLink pair per unordered root pair), the sweep's grouping repair and the release
	/// queue's checks may take. Runs on catch-up steps too. 0 or less: no time limit.
	/// </summary>
	public float GroupMsPerTick { get; set; } = 0.25f;

	/// <summary>
	/// The most grouping checks (ensures, release checks) one fixed step makes. A check the count
	/// or the lane refuses is retried on the component's next sweep visit. 0 or less: no count cap.
	/// </summary>
	public int GroupChecksPerTick { get; set; } = 32;

	/// <summary>
	/// Whether two roots already joined by joints (the way Sandbox's Duplicator walks a
	/// contraption) are grouped without a ManualLink pair. False always makes a pair per cross-root
	/// wire pair, which old Blueprint copies and saves expect; true keeps the object count down.
	/// </summary>
	public bool GroupByJoints { get; set; } = true;

	/// <summary>
	/// The migration lane (a Bulk lane): how many milliseconds per fixed step converting legacy
	/// link-pair wires (format 0) to data wires (format 1) may take. Skipped on catch-up steps.
	/// 0 or less: no time limit.
	/// </summary>
	public float MigrationMsPerTick { get; set; } = 0.5f;

	/// <summary>
	/// The most legacy wires one fixed step migrates (migrated or pruned).
	/// </summary>
	public int MigrationsPerTick { get; set; } = 32;

	/// <summary>
	/// Whether legacy wires are migrated to data wires at all. False keeps every legacy wire on its
	/// own link pair and beam (the old build's object count).
	/// </summary>
	public bool MigrateLegacyWires { get; set; } = true;

	/// <summary>
	/// How long (real seconds) a component's root must have been attached before its wires
	/// migrate, so a paste or a moving build isn't picked apart while it settles.
	/// </summary>
	public float MigrateAfterSeconds { get; set; } = 5;

	/// <summary>
	/// The most wire-undo tokens one player may have. A token past it is destroyed (its wires
	/// stay); the oldest go first.
	/// </summary>
	public int MaxWireUndosPerPlayer { get; set; } = 256;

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
	/// How many wires may feed one player's components together (a wire is data; the ManualLink
	/// pairs grouping roots are at most one per root pair). Checked when a player wires; pasted
	/// wires aren't refused but count. 0 or less: no limit.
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
		MaxWorkMsBetweenSteps = fresh.MaxWorkMsBetweenSteps;
		MaxWorkMsPerOwnerPerTick = fresh.MaxWorkMsPerOwnerPerTick;
		RemovalMsPerTick = fresh.RemovalMsPerTick;
		RemoveObjectsPerTick = fresh.RemoveObjectsPerTick;
		ImmediateRoots = fresh.ImmediateRoots;
		GroupMsPerTick = fresh.GroupMsPerTick;
		GroupChecksPerTick = fresh.GroupChecksPerTick;
		GroupByJoints = fresh.GroupByJoints;
		MigrationMsPerTick = fresh.MigrationMsPerTick;
		MigrationsPerTick = fresh.MigrationsPerTick;
		MigrateLegacyWires = fresh.MigrateLegacyWires;
		MigrateAfterSeconds = fresh.MigrateAfterSeconds;
		MaxWireUndosPerPlayer = fresh.MaxWireUndosPerPlayer;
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
