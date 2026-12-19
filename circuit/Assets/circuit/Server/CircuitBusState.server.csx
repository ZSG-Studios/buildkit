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
}
