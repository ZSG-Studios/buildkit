/// <summary>
/// A secondary-fire pick, as the tool hands it to the host. Everything except
/// <see cref="Constructs"/> came from the client, so the host checks all of it.
/// </summary>
public sealed class AlignPickRequest
{
	/// <summary>
	/// What to make from the click.
	/// </summary>
	public AlignPickMode Mode { get; set; }

	/// <summary>
	/// The object that was clicked (the map counts too).
	/// </summary>
	public GameObject Target { get; set; }

	/// <summary>
	/// The hit in <see cref="Target"/>'s local space. Its rotation looks along the surface normal.
	/// </summary>
	public Transform LocalHit { get; set; }

	/// <summary>
	/// Where the player's eyes are, on the host, to check reach.
	/// </summary>
	public Vector3 Eye { get; set; }

	/// <summary>
	/// The player's constructs, which the host adds to.
	/// </summary>
	public AlignConstructSet Constructs { get; set; }
}
