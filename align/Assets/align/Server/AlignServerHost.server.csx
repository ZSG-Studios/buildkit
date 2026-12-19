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

	/// <summary>
	/// Align's limits on this host. Change its properties to tighten them.
	/// </summary>
	public static AlignPolicy Policy() => policy;

	/// <summary>
	/// Each player's recent requests, for <see cref="AlignPolicy.MaxRequestsPerSecond"/>.
	/// </summary>
	public static AlignRateLimit Rate() => rate;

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

		var scene = request?.Target?.Scene;
		if ( scene is not null ) AlignMover.PruneDeparted( scene, Connected() );

		return AlignActions.Act( caller, request );
	}

	/// <summary>
	/// Forgets the request times of players who are no longer connected. Returns how many were forgotten.
	/// Their undo markers are removed on the next action (<see cref="AlignMover.PruneDeparted"/>), and
	/// their constructs live on their tool, which leaves with their player.
	/// </summary>
	public static int PruneDeparted() => rate.Prune( Connected() );

	static HashSet<Guid> Connected() => Connection.All.Select( c => c.Id ).ToHashSet();

	/// <summary>
	/// Whether a request from <paramref name="caller"/> may run now: there is a caller and they are
	/// under the rate limit. Every admitted request counts, even one refused later. Returns null or a
	/// reason code.
	/// </summary>
	static string Admit( Connection caller )
	{
		if ( caller is null ) return "align.refuse.unavailable";

		PruneDeparted();
		return rate.TryUse( caller.Id, Time.Now, policy.MaxRequestsPerSecond ) ? null : "align.refuse.rate";
	}
}
