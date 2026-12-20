/// <summary>
/// The ToolMode members only a Circuit place tool can reach, as delegates its shared
/// <see cref="CircuitPlacer"/> calls through. Each tool fills them in once against itself
/// (Wiring); the placer then runs the whole action chain identically for both tools.
/// </summary>
public sealed class CircuitPlaceHooks
{
	/// <summary>
	/// Fires the tool-action event at the top of the host RPC. False when a listener cancelled it.
	/// </summary>
	public Func<ToolInput, bool> FireToolAction { get; set; }

	/// <summary>
	/// Whether the caller may act on the object at the point.
	/// </summary>
	public Func<ToolMode.SelectionPoint, bool> CanTarget { get; set; }

	/// <summary>
	/// Sets a component's player-editable settings from copied JSON (host only).
	/// </summary>
	public Action<Component, string> Apply { get; set; }

	/// <summary>
	/// Names the player as an object's owner, before its network spawn.
	/// </summary>
	public Action<GameObject> SetOwner { get; set; }

	/// <summary>
	/// Tracks an object the action created, for the post-action listeners.
	/// </summary>
	public Action<GameObject> Track { get; set; }

	/// <summary>
	/// Puts an object on the player's undo history, under <paramref name="title"/>.
	/// </summary>
	public Action<GameObject, string> Undo { get; set; }

	/// <summary>
	/// Fires the post-action event once the action has succeeded.
	/// </summary>
	public Action<ToolInput> Post { get; set; }
}
