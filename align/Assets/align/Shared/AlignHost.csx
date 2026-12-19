/// <summary>
/// The host side of Align, as hooks. The tool is shared, but the work and the rules run only on
/// the host, in Server/AlignServerHost.server.csx, which fills these in when it loads. Clients never
/// have that file, so on a client every hook is null.
/// </summary>
public sealed class AlignHostHooks
{
	/// <summary>
	/// Turns a click into a construct (or a pending click) and adds it to the request's set.
	/// Returns null on success, or a refusal reason code (a phrase key).
	/// </summary>
	public System.Func<Connection, AlignPickRequest, string> Pick { get; set; }

	/// <summary>
	/// Adds a point at the average of every point in the set. Returns null or a refusal reason code.
	/// </summary>
	public System.Func<Connection, AlignConstructSet, string> Average { get; set; }

	/// <summary>
	/// Performs an action on the request's target. Never returns null.
	/// </summary>
	public System.Func<Connection, AlignActionRequest, AlignActionResult> Act { get; set; }

	/// <summary>
	/// Whether the caller may change their construct list now (remove one or clear them).
	/// Returns null, or a refusal reason code.
	/// </summary>
	public System.Func<Connection, string> Edit { get; set; }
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
