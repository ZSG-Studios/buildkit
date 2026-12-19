/// <summary>
/// A player's request to copy objects into their blueprint, as the tool hands it to the host.
/// The tool has already fired the tool action and checked the aimed object; the host checks the rest.
/// </summary>
public sealed class BlueprintSelection
{
	/// <summary>
	/// Who is copying.
	/// </summary>
	public Connection Caller { get; set; }

	/// <summary>
	/// The copying player. An area selection must be centred within the policy's copy distance of them.
	/// </summary>
	public Player Player { get; set; }

	/// <summary>
	/// The aimed object: the start of a connected selection. Unused for an area selection.
	/// </summary>
	public GameObject Target { get; set; }

	/// <summary>
	/// The aimed point in the world: the copy origin, and the centre of an area selection.
	/// </summary>
	public Vector3 Point { get; set; }

	/// <summary>
	/// The player's view yaw, which becomes the blueprint's forward.
	/// </summary>
	public float Yaw { get; set; }

	/// <summary>
	/// True for an area selection (a box around <see cref="Point"/>), false for a connected one
	/// (<see cref="Target"/> and everything joined, linked or wired to it).
	/// </summary>
	public bool Area { get; set; }

	/// <summary>
	/// The edge length of the area selection box. The host clamps it to the policy.
	/// </summary>
	public float AreaSize { get; set; }

	/// <summary>
	/// For an area selection, also take everything connected to what's in the box.
	/// </summary>
	public bool AreaConnected { get; set; }

	/// <summary>
	/// Whether the caller may copy an object. Null uses the object's own access rule
	/// (<c>HasAccess</c>, which follows Sandbox's prop protection).
	/// </summary>
	public System.Func<GameObject, bool> CanAccess { get; set; }

	/// <summary>
	/// Sends one chunk of the copy back to the player, returning false once that's no longer possible
	/// (the tool is gone). When set, the host queues the copy and sends it chunk by chunk at the policy's
	/// transfer rate; null sends nothing (the copy is only held on the host).
	/// </summary>
	public System.Func<BlueprintChunk, bool> Send { get; set; }
}
