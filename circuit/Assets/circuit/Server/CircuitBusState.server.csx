//
// Host only. The bookkeeping behind CircuitBus.
//

/// <summary>
/// Who is on which channel, the latest value sent in each channel's slots and who sent it, who
/// waits for room, and the slot resets due at the next step.
/// </summary>
public sealed class CircuitBusState
{
	/// <summary>
	/// The components on each channel.
	/// </summary>
	public readonly Dictionary<string, HashSet<CircuitComponent>> Members = new();

	/// <summary>
	/// The channel each component is on.
	/// </summary>
	public readonly Dictionary<CircuitComponent, string> ChannelOf = new();

	/// <summary>
	/// The latest value in each slot of each channel: channel → slot → value.
	/// </summary>
	public readonly Dictionary<string, Dictionary<string, CircuitValue>> Latest = new();

	/// <summary>
	/// Who sent the latest value in each slot of each channel: channel → slot → sender.
	/// </summary>
	public readonly Dictionary<string, Dictionary<string, CircuitComponent>> Senders = new();

	/// <summary>
	/// The slots each member last sent on its channel (the reverse of <see cref="Senders"/>), so a
	/// member that leaves finds its slots without walking the channel's.
	/// </summary>
	public readonly Dictionary<CircuitComponent, List<string>> HeldSlots = new();

	/// <summary>
	/// Components waiting for room on each full channel, longest-waiting first. Entries are dropped
	/// lazily: one that no longer waits for that channel (<see cref="WaitingFor"/> is the truth), or
	/// is gone or inactive, is skipped when its turn comes.
	/// </summary>
	public readonly Dictionary<string, Queue<CircuitComponent>> Waiting = new();

	/// <summary>
	/// How many components really wait for each channel (<see cref="Waiting"/> may hold stale entries).
	/// </summary>
	public readonly Dictionary<string, int> WaitingCount = new();

	/// <summary>
	/// The full channel each waiting component wants.
	/// </summary>
	public readonly Dictionary<CircuitComponent, string> WaitingFor = new();

	/// <summary>
	/// Slots whose sender left, by channel: reset to their default for the remaining members once, at
	/// the next step, however many members left (a channel emptying costs O(members), not O(members²)).
	/// </summary>
	public readonly Dictionary<string, HashSet<string>> ResetDue = new();

	/// <summary>
	/// The due resets being sent, channel and slot side by side (reused, so a step allocates nothing).
	/// </summary>
	public readonly List<string> ResetChannels = new();

	/// <summary>
	/// The slots of <see cref="ResetChannels"/>.
	/// </summary>
	public readonly List<string> ResetSlots = new();

	/// <summary>
	/// Values handed to members (lifetime), for tests and diagnostics.
	/// </summary>
	public long Deliveries;

	/// <summary>
	/// Reused delivery lists (one per broadcast in progress), so sends allocate nothing.
	/// </summary>
	public readonly Stack<List<CircuitComponent>> SpareMembers = new();

	/// <summary>
	/// Reused slot lists for joins and leaves.
	/// </summary>
	public readonly Stack<List<string>> SpareSlots = new();

	/// <summary>
	/// Reused due-reset sets (<see cref="ResetDue"/>), so steps with leaves allocate nothing.
	/// </summary>
	public readonly Stack<HashSet<string>> SpareDue = new();
}
