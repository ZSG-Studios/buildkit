/// <summary>
/// The host side of Align, as hooks. The tools are shared, but the work and the rules run only on
/// the host, in Server/AlignServerHost.server.csx, which fills these in when it loads. Clients never
/// have that file, so on a client every hook is null.
/// </summary>
public sealed class AlignHostHooks
{
	/// <summary>
	/// Checks whether a player may use Align on an object. Returns null when they may, or a
	/// refusal reason code (a phrase key) when they may not.
	/// </summary>
	public System.Func<Connection, GameObject, string> Probe { get; set; }
}

/// <summary>
/// Where shared code reaches the host side of Align.
/// </summary>
public static class AlignHost
{
	static readonly AlignHostHooks hooks = new();

	/// <summary>
	/// The host hooks. Set on the host by Server/AlignServerHost.server.csx, unset on clients.
	/// </summary>
	public static AlignHostHooks Hooks() => hooks;
}
