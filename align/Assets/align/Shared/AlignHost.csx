/// <summary>
/// What the host side of Align provides. It is an object, not a set of delegates: a hotload moves a live
/// script object to the rebuilt types, but cannot rebuild a stored delegate whose signature names one.
/// </summary>
public class AlignHostApi
{
	/// <summary>
	/// Turns a click into a construct (or a pending click) and adds it to the request's set.
	/// Returns null on success, or a refusal reason code (a phrase key).
	/// </summary>
	public virtual string Pick( Connection caller, AlignPickRequest request ) => null;

	/// <summary>
	/// Adds a point at the average of every point in the set. Returns null or a refusal reason code.
	/// </summary>
	public virtual string Average( Connection caller, AlignConstructSet set ) => null;

	/// <summary>
	/// Performs an action on the request's target. Never returns null.
	/// </summary>
	public virtual AlignActionResult Act( Connection caller, AlignActionRequest request ) => null;

	/// <summary>
	/// Whether the caller may change their construct list now (remove one or clear them).
	/// Returns null, or a refusal reason code.
	/// </summary>
	public virtual string Edit( Connection caller ) => null;
}

/// <summary>
/// The host side of Align, as hooks. Shared code calls these methods; they forward to <see cref="Host"/>,
/// which only the host has. No delegate is stored: a hotload moves a live script object to the rebuilt
/// types, but drops a stored delegate whose signature names one.
/// </summary>
public sealed class AlignHostHooks
{
	/// <summary>The host side, or null on a client.</summary>
	public AlignHostApi Host { get; set; }

	public string Pick( Connection caller, AlignPickRequest request ) =>
		Host is null ? "align.refuse.unavailable" : Host.Pick( caller, request );

	public string Average( Connection caller, AlignConstructSet set ) =>
		Host is null ? "align.refuse.unavailable" : Host.Average( caller, set );

	public AlignActionResult Act( Connection caller, AlignActionRequest request ) => Host?.Act( caller, request );

	public string Edit( Connection caller ) => Host is null ? "align.refuse.unavailable" : Host.Edit( caller );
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
