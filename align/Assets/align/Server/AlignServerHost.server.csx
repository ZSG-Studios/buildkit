//
// Host only: this file runs on the host and is never sent to clients.
// Every Align rule and action is decided here. Startup code below plugs it into AlignHost.
//

AlignHost.Hooks().Pick = ( Connection caller, AlignPickRequest request ) => AlignServerHost.Pick( caller, request );
AlignHost.Hooks().Average = ( Connection caller, AlignConstructSet set ) => AlignServerHost.Average( caller, set );
AlignHost.Hooks().Act = ( Connection caller, AlignActionRequest request ) => AlignServerHost.Act( caller, request );
AlignHost.Hooks().Edit = ( Connection caller ) => AlignServerHost.Edit( caller );

/// <summary>
/// The host side of Align: the entry points behind <see cref="AlignHost.Hooks"/>, and the policy.
/// </summary>
public static class AlignServerHost
{
	static readonly AlignPolicy policy = new();
	static readonly AlignRateLimit rate = new();
	static readonly AlignUndoIndex undo = new();

	/// <summary>
	/// Align's limits on this host. Change its properties to tighten them.
	/// </summary>
	public static AlignPolicy Policy() => policy;

	/// <summary>
	/// Each player's recent requests, for <see cref="AlignPolicy.MaxRequestsPerSecond"/>.
	/// </summary>
	public static AlignRateLimit Rate() => rate;

	/// <summary>
	/// Every live undo marker, per player and server-wide, for trimming, pruning and answering undos
	/// without scanning the scene.
	/// </summary>
	public static AlignUndoIndex Undo() => undo;

	/// <summary>
	/// Turns a click into a construct. Returns null, or a refusal reason code.
	/// </summary>
	public static string Pick( Connection caller, AlignPickRequest request )
	{
		var reason = Admit( caller );
		if ( reason is not null ) return reason;

		return AlignPicker.Pick( request );
	}

	/// <summary>
	/// Adds a point at the average of the set's points. Returns null, or a refusal reason code.
	/// </summary>
	public static string Average( Connection caller, AlignConstructSet set )
	{
		var reason = Admit( caller );
		if ( reason is not null ) return reason;

		return AlignPicker.Average( set );
	}

	/// <summary>
	/// Whether the caller may change their construct list now (remove one, clear them). Returns null,
	/// or a refusal reason code.
	/// </summary>
	public static string Edit( Connection caller ) => Admit( caller );

	/// <summary>
	/// Performs an action. Never returns null.
	/// </summary>
	public static AlignActionResult Act( Connection caller, AlignActionRequest request )
	{
		var reason = Admit( caller );
		if ( reason is not null ) return AlignActionResult.Refuse( reason );

		return AlignActions.Act( caller, request );
	}

	/// <summary>
	/// Forgets players who are no longer connected, now: their request times, and their undo markers in
	/// the active scene. Their constructs live on their tool, which leaves with their player. Requests
	/// do this on their own every <see cref="AlignRateLimit.PruneInterval"/> seconds. Returns how many
	/// players' request times were forgotten.
	/// </summary>
	public static int PruneDeparted() => Prune( Game.ActiveScene, Connected(), null );

	/// <summary>
	/// Forgets the players who aren't in <paramref name="connected"/>: their request times, and their undo
	/// markers in <paramref name="scene"/>. Does nothing when the set can't be trusted: when it is empty
	/// (a game may hide <c>Connection.All</c>) or doesn't hold <paramref name="caller"/> (when given).
	/// Returns how many players' request times were forgotten.
	/// </summary>
	public static int Prune( Scene scene, HashSet<Guid> connected, Connection caller )
	{
		if ( !Trusted( connected, caller ) ) return 0;

		AlignMover.PruneDeparted( scene, connected );
		return rate.Prune( connected );
	}

	/// <summary>
	/// Whether <paramref name="connected"/> looks like the real player list: not empty, and holding
	/// <paramref name="caller"/> when one is given.
	/// </summary>
	public static bool Trusted( HashSet<Guid> connected, Connection caller )
	{
		if ( connected is null || connected.Count == 0 ) return false;

		return caller is null || connected.Contains( caller.Id );
	}

	static HashSet<Guid> Connected() => Connection.All.Select( c => c.Id ).ToHashSet();

	/// <summary>
	/// Whether a request from <paramref name="caller"/> may run now: there is a caller and they are
	/// under the rate limit. Every admitted request counts, even one refused later. Players who left
	/// are forgotten first, at most once every <see cref="AlignRateLimit.PruneInterval"/> seconds.
	/// Returns null or a reason code.
	/// </summary>
	static string Admit( Connection caller )
	{
		if ( caller is null ) return "align.refuse.unavailable";

		if ( rate.PruneDue( Time.Now, AlignRateLimit.PruneInterval ) ) Prune( Game.ActiveScene, Connected(), caller );

		return rate.TryUse( caller.Id, Time.Now, policy.MaxRequestsPerSecond ) ? null : "align.refuse.rate";
	}
}
