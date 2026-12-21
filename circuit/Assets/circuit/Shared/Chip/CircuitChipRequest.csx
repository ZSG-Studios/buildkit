/// <summary>
/// A player's request to place a chip or change one, as the chip tool hands it to the host.
/// </summary>
public sealed class CircuitChipRequest
{
	/// <summary>
	/// Host-only confirmation evidence. The tool never takes these strings from the player.
	/// </summary>
	public int District { get; set; }
	public string LayoutReview { get; set; }
	public string NativeReview { get; set; }

	/// <summary>The requesting player.</summary>
	public Connection Caller { get; set; }

	/// <summary>
	/// The uploaded program: a packed <see cref="CircuitChipBundle"/>.
	/// </summary>
	public string Bundle { get; set; }

	/// <summary>
	/// The chip to change, or null to place a new one.
	/// </summary>
	public CircuitChipComponent Target { get; set; }

	/// <summary>
	/// Where to place a new chip: the surface point, forward pointing out of the surface.
	/// </summary>
	public Transform Surface { get; set; }

	/// <summary>
	/// The object a new chip is placed on, to weld to (null or the world freezes it).
	/// </summary>
	public GameObject WeldTo { get; set; }
}
