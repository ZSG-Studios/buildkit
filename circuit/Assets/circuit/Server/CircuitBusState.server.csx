//
// Host only. The bookkeeping behind CircuitBus.
//

/// <summary>
/// Who is on which channel, the latest value sent in each channel's slots and who sent it.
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
	/// Components waiting for room on each full channel, longest-waiting first.
	/// </summary>
	public readonly Dictionary<string, List<CircuitComponent>> Waiting = new();

	/// <summary>
	/// The full channel each waiting component wants.
	/// </summary>
	public readonly Dictionary<CircuitComponent, string> WaitingFor = new();

	/// <summary>
	/// Reused delivery lists (one per broadcast in progress), so sends allocate nothing.
	/// </summary>
	public readonly Stack<List<CircuitComponent>> SpareMembers = new();

	/// <summary>
	/// Reused slot lists for joins and leaves.
	/// </summary>
	public readonly Stack<List<string>> SpareSlots = new();
}
