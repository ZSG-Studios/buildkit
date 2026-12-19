//
// Host only. The bookkeeping behind CircuitSystem.
//

/// <summary>
/// What CircuitSystem keeps between calls: the live components, who listens to whom, the
/// per-owner evaluation queues, this tick's loop-guard counters and budgets, the per-owner counts
/// and the readout watchers. Everything a tick walks is kept as its own set (thinkers, native
/// emitters, a sliced sweep), so an idle contraption costs next to nothing per tick.
/// </summary>
public sealed class CircuitSystemState
{
	/// <summary>
	/// Components alive on the host.
	/// </summary>
	public readonly HashSet<CircuitComponent> Live = new();

	/// <summary>
	/// The host's record of each live component (owner and counted wires).
	/// </summary>
	public readonly Dictionary<CircuitComponent, CircuitComponentEntry> Entries = new();

	/// <summary>
	/// The live components again, walkable by index, for the sliced wire sweep.
	/// </summary>
	public readonly CircuitComponentRing Order = new();

	/// <summary>
	/// Live components that think every tick (time gates, sensors, chips).
	/// </summary>
	public readonly CircuitComponentRing Thinkers = new();

	/// <summary>
	/// Live components with a native (stock Sandbox) output that something is linked to, re-sent every
	/// tick. A component joins when it attaches linked or when the sweep finds a new link on it, and
	/// leaves when its links are gone, so unlinked outputs cost nothing per tick.
	/// </summary>
	public readonly CircuitComponentRing Emitters = new();

	/// <summary>
	/// For each source, the components with a wire from it.
	/// </summary>
	public readonly Dictionary<CircuitComponent, HashSet<CircuitComponent>> Listeners = new();

	/// <summary>
	/// For each target, the sources it listens to (may hold a few stale entries; only used to
	/// take a leaving component out of <see cref="Listeners"/> without walking every source).
	/// </summary>
	public readonly Dictionary<CircuitComponent, HashSet<CircuitComponent>> Sources = new();

	/// <summary>
	/// Components that went away but may still exist (disabled), checked a few per tick so a
	/// destroyed source's <see cref="Listeners"/> entry is dropped.
	/// </summary>
	public readonly Queue<CircuitComponent> Departed = new();

	/// <summary>
	/// The evaluation queue of each owner (Guid.Empty: nobody's).
	/// </summary>
	public readonly Dictionary<Guid, Queue<CircuitComponent>> Queues = new();

	/// <summary>
	/// Owners with queued work, in turn order: the queue is worked one component per owner per turn.
	/// </summary>
	public readonly Queue<Guid> Ready = new();

	/// <summary>
	/// The owners in <see cref="Ready"/>.
	/// </summary>
	public readonly HashSet<Guid> ReadySet = new();

	/// <summary>
	/// Chips waiting to evaluate (an input change, or a program to load). Kept apart from the gates'
	/// owner queues because chips are timed by their own lanes (CircuitChipPolicy): a spent gate lane
	/// doesn't hold them back.
	/// </summary>
	public readonly Queue<CircuitComponent> ChipsDirty = new();

	/// <summary>
	/// Components waiting to evaluate, for a quick membership test.
	/// </summary>
	public readonly HashSet<CircuitComponent> Queued = new();

	/// <summary>
	/// Components that hit the loop guard (or a work budget) this tick and evaluate next tick.
	/// </summary>
	public readonly List<CircuitComponent> Deferred = new();

	/// <summary>
	/// The same components as <see cref="Deferred"/>, for a quick membership test.
	/// </summary>
	public readonly HashSet<CircuitComponent> DeferredSet = new();

	/// <summary>
	/// How many times each component evaluated this tick.
	/// </summary>
	public readonly Dictionary<CircuitComponent, int> Evaluations = new();

	/// <summary>
	/// How many evaluations each owner's components ran this tick.
	/// </summary>
	public readonly Dictionary<Guid, int> WorkByOwner = new();

	/// <summary>
	/// Host time each owner's evaluations took this tick, in milliseconds (read through CircuitClock).
	/// </summary>
	public readonly Dictionary<Guid, double> WorkMsByOwner = new();

	/// <summary>
	/// Emptied evaluation queues kept for reuse, so an owner's queue can be dropped when it empties
	/// (a player who leaves leaves nothing behind) without allocating a new one each time.
	/// </summary>
	public readonly Stack<Queue<CircuitComponent>> SpareQueues = new();

	/// <summary>
	/// Components that came alive while their owner (or the server) was at its component cap, from a
	/// paste, a dupe or a save. They stay inert: no evaluation, no think, no native re-send. A few are
	/// looked at every tick and attached once there is room.
	/// </summary>
	public readonly CircuitComponentRing Inert = new();

	/// <summary>
	/// Where the inert components' retry carries on next tick.
	/// </summary>
	public int InertCursor;

	/// <summary>
	/// How many live components each owner has.
	/// </summary>
	public readonly Dictionary<Guid, int> OwnedCount = new();

	/// <summary>
	/// How many wires feed each owner's live components.
	/// </summary>
	public readonly Dictionary<Guid, int> WiresByOwner = new();

	/// <summary>
	/// The live chips of each owner (running or not). Sets, so a count can skip chips already destroyed
	/// but not yet detached (a deferred Destroy), at O(that owner's chips).
	/// </summary>
	public readonly Dictionary<Guid, HashSet<CircuitComponent>> ChipsByOwner = new();

	/// <summary>
	/// The running chips of each owner (see <see cref="CircuitSystem.SetRunning"/>).
	/// </summary>
	public readonly Dictionary<Guid, HashSet<CircuitComponent>> RunningByOwner = new();

	/// <summary>
	/// Components that attached without an owner in the last moments; their owner is read again
	/// before a count is used (the spawn tools and pastes set the owner just after enabling).
	/// </summary>
	public readonly List<CircuitComponent> Recent = new();

	/// <summary>
	/// Components whose readout changed since it was last sent (only watched ones are tracked).
	/// </summary>
	public readonly HashSet<CircuitComponent> Readouts = new();

	/// <summary>
	/// Who is watching which component's readout, by player id.
	/// </summary>
	public readonly Dictionary<Guid, CircuitWatch> Watches = new();

	/// <summary>
	/// How many players watch each component.
	/// </summary>
	public readonly Dictionary<CircuitComponent, int> Watched = new();

	/// <summary>
	/// This tick's physics-query budget (rangers, finders, forcers, chip finds).
	/// </summary>
	public readonly CircuitPhysicsBudget Physics = new();

	/// <summary>
	/// Reused lists, so a tick allocates nothing once warmed up.
	/// </summary>
	public readonly List<CircuitComponent> Buffer = new();

	/// <summary>
	/// A second reused list (the sweep's slice, while <see cref="Buffer"/> holds the thinkers).
	/// </summary>
	public readonly List<CircuitComponent> SweepBuffer = new();

	/// <summary>
	/// Run after the thinkers each tick: the chip pass (set by the chip host).
	/// </summary>
	public System.Action<float> AfterThink;

	/// <summary>
	/// Hands one chat line (speaker, text) to the chips; true hides it. Set by the chip host,
	/// called by the runner once per line.
	/// </summary>
	public System.Func<Connection, string, bool> Chat;

	/// <summary>
	/// The runner component driving <see cref="CircuitSystem.TickIfDue"/>, once one exists.
	/// </summary>
	public CircuitTickRunner Runner;

	/// <summary>
	/// Where the sliced wire sweep carries on next tick.
	/// </summary>
	public int SweepCursor;

	/// <summary>
	/// Ticks run so far.
	/// </summary>
	public long Tick;

	/// <summary>
	/// Evaluations run this tick, across all components.
	/// </summary>
	public int Work;

	/// <summary>
	/// The gate lane (CircuitPolicySettings.MaxWorkMsPerTick): evaluations and the tidy-up sweeps,
	/// opened at the start of every step. Evaluations between steps are carried into its next window.
	/// </summary>
	public readonly CircuitTickBudget Gates = new CircuitTickBudget { Name = "gates" };

	/// <summary>
	/// The removal lane (CircuitPolicySettings.RemovalMsPerTick) the removal queue drains in,
	/// opened at the start of every step and skipped on catch-up steps.
	/// </summary>
	public readonly CircuitTickBudget Removal = new CircuitTickBudget { Name = "removal" };

	/// <summary>
	/// The grouping lane (CircuitPolicySettings.GroupMsPerTick): ensuring group pairs, the sweep's
	/// grouping repair and the release queue's checks, opened at the start of every step. Work done
	/// between steps (a wire made by a tool) is carried into its next window.
	/// </summary>
	public readonly CircuitTickBudget Grouping = new CircuitTickBudget { Name = "grouping" };

	/// <summary>
	/// The migration lane (CircuitPolicySettings.MigrationMsPerTick): converting legacy link-pair
	/// wires to data wires, opened at the start of every step and skipped on catch-up steps.
	/// </summary>
	public readonly CircuitTickBudget Migration = new CircuitTickBudget { Name = "migration" };

	/// <summary>
	/// How many grouping checks (ensures, release checks) this step has made, against
	/// CircuitPolicySettings.GroupChecksPerTick. Reset at the start of every step.
	/// </summary>
	public int GroupChecks;

	/// <summary>
	/// How many group pairs this step has made: the step's first is the grouping lane's admitted
	/// item (about 1.5 ms — two new objects), later ones only while the lane has time. Reset at
	/// the start of every step.
	/// </summary>
	public int GroupPairs;

	/// <summary>
	/// Group pairs queued for release (the target-side object of each), drained a few a step by
	/// <see cref="CircuitGrouping.StepDrain"/>. A pair goes only when it is still tagged and
	/// stamped and no live wire remains between its roots.
	/// </summary>
	public readonly Queue<GameObject> GroupQueue = new();

	/// <summary>
	/// The objects in <see cref="GroupQueue"/>, so a pair is queued once.
	/// </summary>
	public readonly HashSet<GameObject> GroupQueued = new();

	/// <summary>
	/// Per wired component: the root's joint-count hash at its last grouping sweep visit. It never
	/// skips anything: every visit re-ensures the pairs regardless, because a root with pairs still
	/// missing has an unchanged stamp, and skipping on it would deadlock the missing pairs. The
	/// stamp only feeds <see cref="GroupStable"/> — its run of unchanged visits tells the migration
	/// lane the root has settled.
	/// </summary>
	public readonly Dictionary<CircuitComponent, int> GroupVerified = new();

	/// <summary>
	/// Per wired component: how many sweep visits in a row have shown the same
	/// <see cref="GroupVerified"/> stamp (the root settled). The migration lane migrates a
	/// component's legacy wires at 2. Kept in step with <see cref="GroupVerified"/>.
	/// </summary>
	public readonly Dictionary<CircuitComponent, int> GroupStable = new();

	/// <summary>
	/// Where the migration lane carries on next tick (an index into <see cref="Order"/>).
	/// </summary>
	public int MigrationCursor;

	/// <summary>
	/// The wire-undo tokens (one per wiring click group), their index and their hidden root.
	/// Undo runs through the tick runner's <see cref="Global.IUndoEvents"/> listener.
	/// </summary>
	public readonly CircuitWireUndo UndoTokens = new();

	/// <summary>
	/// Reused set of connected owner ids for the token sweep's departed cleanup (every 32 ticks).
	/// </summary>
	public readonly HashSet<Guid> ConnectedScratch = new();

	/// <summary>
	/// Neighbours of one root, gathered while checking whether two roots are joint-grouped (the
	/// grouping lane's scratch, reused between checks).
	/// </summary>
	public readonly HashSet<GameObject> NeighbourScratch = new();

	/// <summary>
	/// Neighbours of the second root (see <see cref="NeighbourScratch"/>).
	/// </summary>
	public readonly HashSet<GameObject> NeighbourScratchB = new();

	/// <summary>
	/// The distinct source roots of the component the sweep is verifying (reused between checks).
	/// </summary>
	public readonly HashSet<GameObject> GroupScratch = new();

	/// <summary>
	/// Host time evaluations took since the last step began, outside it (wires made, pastes, stock
	/// Sandbox inputs). Bounded by MaxWorkMsBetweenSteps and carried into the next window of <see cref="Gates"/>.
	/// </summary>
	public double OutsideMs;

	/// <summary>
	/// The part of <see cref="Gates"/>' spend this step that was carried in from between steps. The
	/// sweeps budget against the step's own spend (Spent - Carried), so carried evaluation time slows
	/// evaluations but never stops the clean-up.
	/// </summary>
	public double Carried;

	/// <summary>
	/// Whether <see cref="CircuitSystem.Step"/> is running (evaluations are charged to the open
	/// window of <see cref="Gates"/>, not carried to the next one).
	/// </summary>
	public bool Stepping;

	/// <summary>
	/// When the last real-time tick ran, so many callers of Tick run it once.
	/// </summary>
	public double LastTickTime = -1;

	/// <summary>
	/// Whether the queue is being worked through right now (evaluations only enqueue then).
	/// </summary>
	public bool Flushing;
}
