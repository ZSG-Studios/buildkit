//
// Host only. One player watching one component's readout.
//

/// <summary>
/// A player's inspect or wire tool aiming at (or pinned to) a component: the host sends that
/// player, and only that player, the component's readout while it changes.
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
