/// <summary>
/// A player's request to place a catalogue component, as the spawning tools hand it to the host.
/// (Script delegates take at most three arguments, so it travels as one object.)
/// </summary>
public sealed class CircuitSpawnRequest
{
	/// <summary>
	/// The player asking.
	/// </summary>
	public Connection Caller { get; set; }

	/// <summary>
	/// The catalogue id of what to place.
	/// </summary>
	public string Entry { get; set; }
	public string Label { get; set; }
	public int District { get; set; }

	/// <summary>Requested monitor size. The host clamps it when placing.</summary>
	public float TvScale { get; set; } = 1f;

	/// <summary>
	/// The surface point: its position, and a rotation whose forward points out of the surface.
	/// </summary>
	public Transform Surface { get; set; }

	/// <summary>
	/// The object placed on, to weld to. Null or the world freezes the component in place instead.
	/// </summary>
	public GameObject WeldTo { get; set; }
}
