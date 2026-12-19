/// <summary>
/// The host side of Circuit, as hooks. The tools are shared, but the work and the rules run only on
/// the host, in Server/CircuitServerHost.server.csx, which fills these in when it loads. Clients never
/// have that file, so on a client every hook is null.
/// </summary>
public sealed class CircuitHostHooks
{
	/// <summary>
	/// Checks whether a player may use Circuit on an object. Returns null when they may, or a
	/// refusal reason code (a phrase key) when they may not.
	/// </summary>
	public System.Func<Connection, GameObject, string> Probe { get; set; }
}

/// <summary>
/// Where shared code reaches the host side of Circuit.
/// </summary>
public static class CircuitHost
{
	static readonly CircuitHostHooks hooks = new();

	/// <summary>
	/// The host hooks. Set on the host by Server/CircuitServerHost.server.csx, unset on clients.
	/// </summary>
	public static CircuitHostHooks Hooks() => hooks;
}
