/// <summary>
/// A player's request to wire <c>Source.Output</c> into <c>Target.Input</c>, as the wire tool
/// hands it to the host. (Script delegates take at most three arguments, so it travels as one object.)
/// </summary>
public sealed class CircuitLinkRequest
{
	/// <summary>
	/// The player asking.
	/// </summary>
	public Connection Caller { get; set; }

	/// <summary>
	/// The component whose output drives the wire.
	/// </summary>
	public CircuitComponent Source { get; set; }

	/// <summary>
	/// The source's output id.
	/// </summary>
	public string Output { get; set; }

	/// <summary>
	/// The component the wire feeds.
	/// </summary>
	public CircuitComponent Target { get; set; }

	/// <summary>
	/// The target's input id.
	/// </summary>
	public string Input { get; set; }
}
