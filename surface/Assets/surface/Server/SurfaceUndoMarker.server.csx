/// <summary>
/// Host only. Sandbox's undo removes objects, so a Surface change is undone through a small hidden
/// object holding this component: when the undo removes it, the prop's look goes back to what it
/// was before the change. One marker per change, so each change is one undo entry.
/// </summary>
public sealed class SurfaceUndoMarker : Component
{
	/// <summary>
	/// The prop that was changed.
	/// </summary>
	public GameObject Target { get; set; }

	/// <summary>
	/// The prop's synced look before the change ("" when it had none).
	/// </summary>
	public string Before { get; set; } = "";

	/// <summary>
	/// The look the change left. An undo does nothing once someone has changed it again.
	/// </summary>
	public string After { get; set; } = "";

	/// <summary>
	/// Who made the change; their rights are checked again when they undo it.
	/// </summary>
	public Connection Caller { get; set; }
}
