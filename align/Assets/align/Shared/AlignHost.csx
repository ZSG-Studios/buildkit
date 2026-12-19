/// <summary>
/// What the host does for Align's tools. The tools are shared, but the work and the rules run
/// only on the host, in Server/AlignHost.server.csx, which registers itself here when it loads.
/// Clients never have that file, so they can't see or change the rules.
/// </summary>
public interface IAlignHost
{
	/// <summary>
	/// Checks whether <paramref name="caller"/> may use Align on <paramref name="target"/>.
	/// Returns null when they may, or a refusal reason code (a phrase key) when they may not.
	/// </summary>
	string Probe( Connection caller, GameObject target );
}

/// <summary>
/// Where the tools find the host side of Align. Null on clients and until the host script loads.
/// </summary>
public static class AlignHost
{
	/// <summary>
	/// The host implementation, set by Server/AlignHost.server.csx.
	/// </summary>
	public static IAlignHost Current { get; set; }
}
