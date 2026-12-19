/// <summary>
/// What the host does for Blueprint's tools. The tools are shared, but the work and the rules run
/// only on the host, in Server/BlueprintHost.server.csx, which registers itself here when it loads.
/// Clients never have that file, so they can't see or change the rules.
/// </summary>
public interface IBlueprintHost
{
	/// <summary>
	/// Checks whether <paramref name="caller"/> may use Blueprint on <paramref name="target"/>.
	/// Returns null when they may, or a refusal reason code (a phrase key) when they may not.
	/// </summary>
	string Probe( Connection caller, GameObject target );
}

/// <summary>
/// Where the tools find the host side of Blueprint. Null on clients and until the host script loads.
/// </summary>
public static class BlueprintHost
{
	/// <summary>
	/// The host implementation, set by Server/BlueprintHost.server.csx.
	/// </summary>
	public static IBlueprintHost Current { get; set; }
}
