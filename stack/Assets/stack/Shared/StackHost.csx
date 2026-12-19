/// <summary>
/// The host side of Stack, as hooks. The tools are shared, but the work and the rules run only on
/// the host, in Server/StackServerHost.server.csx, which fills these in when it loads. Clients never
/// have that file, so on a client every hook is null.
/// </summary>
public sealed class StackHostHooks
{
	/// <summary>
	/// Checks whether a player may use Stack on an object. Returns null when they may, or a
	/// refusal reason code (a phrase key) when they may not.
	/// </summary>
	public System.Func<Connection, GameObject, string> Probe { get; set; }
}

/// <summary>
/// Where shared code reaches the host side of Stack.
/// </summary>
public static class StackHost
{
	static readonly StackHostHooks hooks = new();

	/// <summary>
	/// The host hooks. Set on the host by Server/StackServerHost.server.csx, unset on clients.
	/// </summary>
	public static StackHostHooks Hooks() => hooks;
}
