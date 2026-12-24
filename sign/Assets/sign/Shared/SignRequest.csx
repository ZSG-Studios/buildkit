/// <summary>One place or update action, as the host checks it.</summary>
public sealed class SignRequest
{
	public Connection Caller { get; set; }
	/// <summary>The object aimed at: the surface to place on, or the screen to update.</summary>
	public GameObject Target { get; set; }
	public Vector3 Position { get; set; }
	public Vector3 Normal { get; set; }
	public Vector3 ViewForward { get; set; }
	public string Design { get; set; }
}
