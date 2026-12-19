/// <summary>
/// One call to the host's <see cref="StackHostHooks.Start"/>: who asked, what they aimed at, what they
/// asked for and how the tool wants to hear back.
/// </summary>
public sealed class StackStart
{
	/// <summary>
	/// The player asking (the RPC caller).
	/// </summary>
	public Connection Caller { get; set; }

	/// <summary>
	/// What the toolgun hit.
	/// </summary>
	public GameObject Target { get; set; }

	/// <summary>
	/// The clamped request.
	/// </summary>
	public StackRequest Request { get; set; }

	/// <summary>
	/// The tool's callbacks, or null.
	/// </summary>
	public StackJobEvents Events { get; set; }
}
