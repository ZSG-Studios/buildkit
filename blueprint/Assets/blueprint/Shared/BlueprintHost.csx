/// <summary>
/// The host side of Blueprint, as hooks. The tools are shared, but the work and the rules run only on
/// the host, in Server/BlueprintServerHost.server.csx, which fills these in when it loads. Clients never
/// have that file, so on a client every hook is null.
/// </summary>
public sealed class BlueprintHostHooks
{
	/// <summary>
	/// Checks whether a player may use Blueprint on an object. Returns null when they may, or a
	/// refusal reason code (a phrase key) when they may not.
	/// </summary>
	public System.Func<Connection, GameObject, string> Probe { get; set; }
}

/// <summary>
/// Where shared code reaches the host side of Blueprint.
/// </summary>
public static class BlueprintHost
{
	static readonly BlueprintHostHooks hooks = new();

	/// <summary>
	/// The host hooks. Set on the host by Server/BlueprintServerHost.server.csx, unset on clients.
	/// </summary>
	public static BlueprintHostHooks Hooks() => hooks;
}
