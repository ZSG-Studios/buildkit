//
// Host only: this file runs on the host and is never sent to clients.
// Every Align rule and action is decided here. Startup code below plugs it into AlignHost.
//

new AlignHostAdapter().Bind();

/// <summary>
/// Bind one stateless instance so every startup hook uses a named instance method.
/// </summary>
public sealed class AlignHostAdapter
{
	public void Bind()
	{
		var hooks = AlignHost.Hooks();
		hooks.Pick = Pick;
		hooks.Average = Average;
		hooks.Act = Act;
		hooks.Edit = Edit;
	}

	/// <summary>
	/// Forward the click and its construct set.
	/// </summary>
	public string Pick( Connection caller, AlignPickRequest request ) => AlignServerHost.Pick( caller, request );

	/// <summary>
	/// Forward the caller's construct set for averaging.
	/// </summary>
	public string Average( Connection caller, AlignConstructSet set ) => AlignServerHost.Average( caller, set );

	/// <summary>
	/// Return the host action result, including any refusal or undo marker.
	/// </summary>
	public AlignActionResult Act( Connection caller, AlignActionRequest request ) => AlignServerHost.Act( caller, request );

	/// <summary>
	/// Ask the host to admit a construct edit.
	/// </summary>
	public string Edit( Connection caller ) => AlignServerHost.Edit( caller );
}

/// <summary>
/// The host side of Align: the entry points behind <see cref="AlignHost.Hooks"/>, and the policy.
/// </summary>
public static class AlignServerHost
{
	static readonly AlignPolicy policy = new();
	static readonly AlignRateLimit rate = new();
	static readonly AlignUndoIndex undo = new();
	static readonly AlignRequestMeter meter = new();
	static readonly HashSet<Guid> connectedIds = new();

	/// <summary>
	/// Align's limits on this host. Change its properties to tighten them.
	/// </summary>
	public static AlignPolicy Policy() => policy;

	/// <summary>
	/// Each player's recent requests, for <see cref="AlignPolicy.MaxRequestsPerSecond"/>, and the
	/// server-wide count of this step, for <see cref="AlignPolicy.MaxRequestsPerTickTotal"/>.
	/// </summary>
	public static AlignRateLimit Rate() => rate;

	/// <summary>
	/// Every live undo marker, per player and server-wide, for trimming, pruning and answering undos
	/// without scanning the scene.
	/// </summary>
	public static AlignUndoIndex Undo() => undo;

	/// <summary>
	/// What admitted requests cost the host: this step's total and the slowest of each kind.
	/// </summary>
	public static AlignRequestMeter Meter() => meter;

	/// <summary>
	/// Turns a click into a construct. Returns null, or a refusal reason code.
	/// </summary>
	public static string Pick( Connection caller, AlignPickRequest request )
	{
		var reason = Admit( caller );
		if ( reason is not null ) return reason;

		var mark = meter.Mark( Time.NowDouble, policy.RequestsMsPerTick );
		string result;
		try
		{
			result = AlignPicker.Pick( request );
		}
		finally
		{
			var ms = meter.Charge( mark );
			if ( request is not null && ( request.Mode == AlignPickMode.Bone || request.Mode == AlignPickMode.Attachment ) )
			{
				if ( ms > meter.LargestModelPointMs ) meter.LargestModelPointMs = ms;
			}
			else if ( ms > meter.LargestPickMs ) meter.LargestPickMs = ms;
		}

		return result;
	}

	/// <summary>
	/// Adds a point at the average of the set's points. Returns null, or a refusal reason code.
	/// </summary>
	public static string Average( Connection caller, AlignConstructSet set )
	{
		var reason = Admit( caller );
		if ( reason is not null ) return reason;

		var mark = meter.Mark( Time.NowDouble, policy.RequestsMsPerTick );
		string result;
		try
		{
			result = AlignPicker.Average( set );
		}
		finally
		{
			var ms = meter.Charge( mark );
			if ( ms > meter.LargestAverageMs ) meter.LargestAverageMs = ms;
		}

		return result;
	}

	/// <summary>
	/// Whether the caller may change their construct list now (remove one, clear them). Returns null,
	/// or a refusal reason code. The edit itself is a list change on the tool, so it isn't timed.
	/// </summary>
	public static string Edit( Connection caller ) => Admit( caller );

	/// <summary>
	/// Performs an action. Never returns null.
	/// </summary>
	public static AlignActionResult Act( Connection caller, AlignActionRequest request )
	{
		var reason = Admit( caller );
		if ( reason is not null ) return AlignActionResult.Refuse( reason );

		var mark = meter.Mark( Time.NowDouble, policy.RequestsMsPerTick );
		AlignActionResult result;
		try
		{
			result = AlignActions.Act( caller, request );
		}
		finally
		{
			var ms = meter.Charge( mark );
			if ( ms > meter.LargestActMs ) meter.LargestActMs = ms;
		}

		return result;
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

	/// <summary>
	/// The ids of every connected player, and every simulated owner a test put in
	/// <see cref="AlignOwners"/>. One set, refilled on each call.
	/// </summary>
	static HashSet<Guid> Connected()
	{
		connectedIds.Clear();
		AlignOwners.AddConnectedIds( connectedIds );
		return connectedIds;
	}

	/// <summary>
	/// Whether a request from <paramref name="caller"/> may run now (see <see cref="Admit(Guid, double, float)"/>).
	/// Players who left are forgotten first, at most once every <see cref="AlignRateLimit.PruneInterval"/>
	/// seconds. Returns null or a reason code.
	/// </summary>
	static string Admit( Connection caller )
	{
		if ( caller is null || !AlignGameItems.Allows( "align" ) ) return "align.refuse.unavailable";

		// PruneDue advances the timer. Leave cleanup due until the request lane has time.
		if ( meter.HasTime( Time.NowDouble, policy.RequestsMsPerTick ) &&
			rate.PruneDue( Time.Now, AlignRateLimit.PruneInterval ) )
			Prune( Game.ActiveScene, Connected(), caller );

		return Admit( caller.Id, Time.NowDouble, Time.Now );
	}

	/// <summary>
	/// Whether a request from the player <paramref name="playerId"/> may run in the step stamped
	/// <paramref name="step"/> at <paramref name="now"/> seconds: the player is under
	/// <see cref="AlignPolicy.MaxRequestsPerSecond"/> ("rate"), then the step's request lane has time
	/// left under <see cref="AlignPolicy.RequestsMsPerTick"/> ("server_busy"), then the server is
	/// under <see cref="AlignPolicy.MaxRequestsPerTickTotal"/> this step ("server_busy"). Every
	/// request that passes the player's limit counts toward it, even one the server then refuses or
	/// the action refuses later; a request the time cap refuses takes no count slot. Returns null or
	/// a reason code. The hooks pass <c>Time.NowDouble</c> and <c>Time.Now</c>; tests drive it with
	/// simulated owners and the clock override.
	/// </summary>
	public static string Admit( Guid playerId, double step, float now )
	{
		if ( playerId == Guid.Empty ) return "align.refuse.unavailable";
		if ( !rate.TryUse( playerId, now, policy.MaxRequestsPerSecond ) ) return "align.refuse.rate";
		if ( !meter.HasTime( step, policy.RequestsMsPerTick ) ) return "align.refuse.server_busy";
		if ( !rate.TryUseStep( step, policy.MaxRequestsPerTickTotal ) ) return "align.refuse.server_busy";

		return null;
	}
}
