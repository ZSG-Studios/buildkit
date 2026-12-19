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
	/// Called once with every root the paste will create, before the first one appears, so the tool
	/// can add them to one undo entry.
	/// </summary>
	public System.Action<List<GameObject>> OnCreated { get; set; }
}
