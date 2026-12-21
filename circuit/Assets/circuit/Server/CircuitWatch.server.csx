//
// Host only. One player watching one component's readout.
//

/// <summary>
/// Wire watches one aimed or pinned component. The host sends changes only to the
/// player watching it.
/// </summary>
public sealed class CircuitWatch
{
	/// <summary>
	/// The watching player.
	/// </summary>
	public Connection Viewer;

	/// <summary>
	/// The component watched.
	/// </summary>
	public CircuitComponent Target;

	/// <summary>
	/// The readout last sent, so an unchanged one isn't sent again.
	/// </summary>
	public string Last;
}
