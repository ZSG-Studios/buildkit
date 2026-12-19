/// <summary>
/// A player's request to paste their blueprint, as the tool hands it to the host.
/// </summary>
public sealed class BlueprintPasteRequest
{
	/// <summary>
	/// Who is pasting.
	/// </summary>
	public Connection Caller { get; set; }

	/// <summary>
	/// The pasting player, for the distance check, limits and spawn events.
	/// </summary>
	public Player Player { get; set; }

	/// <summary>
	/// The aimed point, or null when nothing is aimed at. Unused when pasting at the original position.
	/// </summary>
	public Vector3? Point { get; set; }

	/// <summary>
	/// The player's view yaw: the blueprint's forward when placed.
	/// </summary>
	public float Yaw { get; set; }

	/// <summary>
	/// Freeze every pasted body.
	/// </summary>
	public bool Frozen { get; set; } = true;

	/// <summary>
	/// Paste exactly where the blueprint was copied instead of at the aim point.
	/// </summary>
	public bool AtOriginal { get; set; }

	/// <summary>
	/// Keep welds, ropes, no-collides and other constraints. Wires are always kept.
	/// </summary>
	public bool KeepConstraints { get; set; } = true;

	/// <summary>
	/// Called once, right after <see cref="OnUndo"/> took the paste, with every root the paste will
	/// create, before the first one appears. For a paste read in its request this runs inside the
	/// request, so the tool can report the roots as created by its action. A paste that waits in line,
	/// or takes several ticks to read, is read on a later tick, and this runs then.
	/// </summary>
	public System.Action<List<GameObject>> OnCreated { get; set; }

	/// <summary>
	/// Called once, when the paste is read, with the one object to put in the player's undo history for
	/// the whole paste: the root itself for a single root, otherwise a host-only bundle that removes
	/// every root when undone. One undo entry, one history update. Returns whether the entry was made;
	/// false (the player died or put the toolgun away before a paste that waited was read) drops the
	/// paste, so nothing reaches the world that its player can't undo.
	/// </summary>
	public System.Func<GameObject, bool> OnUndo { get; set; }
}
