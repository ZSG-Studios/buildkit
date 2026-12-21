/// <summary>Claim a root with Supported. Claimed doors never fall through to prop motion.
/// The game owns authorization, state and safe physical execution on its own doors.</summary>
public sealed class CircuitDoorAdapter
{
	public System.Func<GameObject, bool> Supported { get; set; }
	public System.Func<GameObject, Connection, string, bool> Allowed { get; set; }
	public System.Func<GameObject, bool> Open { get; set; }
	public System.Func<GameObject, bool> Locked { get; set; }
	public System.Func<GameObject, Connection, string, bool> Act { get; set; }
	public System.Func<GameObject, bool> Detach { get; set; }
}
