//
// Host only. The bookkeeping behind CircuitSystem.
//

/// <summary>
/// What CircuitSystem keeps between calls: the live components, who listens to whom, the
/// evaluation queue and this tick's loop-guard counters.
/// </summary>
public sealed class CircuitSystemState
{
	/// <summary>
	/// Components alive on the host.
	/// </summary>
	public readonly HashSet<CircuitComponent> Live = new();

	/// <summary>
	/// For each source, the components with a wire from it.
	/// </summary>
	public readonly Dictionary<CircuitComponent, HashSet<CircuitComponent>> Listeners = new();

	/// <summary>
	/// Components waiting to evaluate, in order.
	/// </summary>
	public readonly Queue<CircuitComponent> Dirty = new();

	/// <summary>
	/// The same components as <see cref="Dirty"/>, for a quick membership test.
	/// </summary>
	public readonly HashSet<CircuitComponent> Queued = new();

	/// <summary>
	/// Components that hit the loop guard this tick and evaluate next tick.
	/// </summary>
	public readonly List<CircuitComponent> Deferred = new();

	/// <summary>
	/// How many times each component evaluated this tick.
	/// </summary>
	public readonly Dictionary<CircuitComponent, int> Evaluations = new();

	/// <summary>
	/// Components whose readout changed since it was last sent.
	/// </summary>
	public readonly HashSet<CircuitComponent> Readouts = new();

	/// <summary>
	/// Ticks run so far.
	/// </summary>
	public long Tick;

	/// <summary>
	/// Evaluations run this tick, across all components.
	/// </summary>
	public int Work;

	/// <summary>
	/// When the last real-time tick ran, so many components calling Tick run it once.
	/// </summary>
	public double LastTickTime = -1;

	/// <summary>
	/// Whether the queue is being worked through right now (evaluations only enqueue then).
	/// </summary>
	public bool Flushing;
}
