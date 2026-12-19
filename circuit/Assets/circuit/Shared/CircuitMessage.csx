/// <summary>
/// One value sent over a wireless channel: which channel, which slot on it ("A", "On"…) and the
/// value. (Script delegates can't take four arguments, so the send hook takes it as one object.)
/// </summary>
public sealed class CircuitMessage
{
	/// <summary>
	/// The channel's full name, scope included ("radio:&lt;owner&gt;:5").
	/// </summary>
	public string Channel { get; set; }

	/// <summary>
	/// The slot on the channel.
	/// </summary>
	public string Slot { get; set; }

	/// <summary>
	/// The value sent.
	/// </summary>
	public CircuitValue Value { get; set; }
}
