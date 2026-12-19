//
// Host only. An amount per player per second.
//

/// <summary>
/// How much of something (characters sent, say) each player has used in the current one-second
/// window: a fixed window per player that starts with their first use. Players whose window has
/// passed are forgotten at most once a second, so players who left don't stay on record.
/// </summary>
public sealed class CircuitAllowance
{
	readonly Dictionary<Guid, CircuitAllowanceWindow> windows = new();
	double prunedAt = double.NegativeInfinity;

	/// <summary>
	/// Uses <paramref name="amount"/> of <paramref name="player"/>'s <paramref name="perSecond"/>
	/// at <paramref name="now"/> if it fits. Returns whether it did. 0 or less: no limit. An amount
	/// bigger than the whole allowance fits only into an empty window, so it isn't refused forever.
	/// </summary>
	public bool TryUse( Guid player, double now, int amount, int perSecond )
	{
		if ( now - prunedAt >= 1 || now < prunedAt ) Prune( now );
		if ( perSecond <= 0 ) return true;

		if ( !windows.TryGetValue( player, out var window ) )
		{
			window = new CircuitAllowanceWindow();
			windows[player] = window;
		}

		if ( now - window.Start >= 1 || now < window.Start )
		{
			window.Start = now;
			window.Used = 0;
		}

		if ( window.Used > 0 && window.Used + amount > perSecond ) return false;

		window.Used += Math.Max( 0, amount );
		return true;
	}

	/// <summary>
	/// How much <paramref name="player"/> has used in their current window.
	/// </summary>
	public int Used( Guid player ) => windows.TryGetValue( player, out var window ) ? window.Used : 0;

	/// <summary>
	/// How many players are on record.
	/// </summary>
	public int Players => windows.Count;

	/// <summary>
	/// Forgets every player whose window has passed at <paramref name="now"/>.
	/// </summary>
	public void Prune( double now )
	{
		prunedAt = now;
		List<Guid> gone = null;
		foreach ( var entry in windows )
		{
			if ( now - entry.Value.Start < 1 && now >= entry.Value.Start ) continue;

			gone ??= new List<Guid>();
			gone.Add( entry.Key );
		}

		if ( gone is null ) return;
		foreach ( var player in gone ) windows.Remove( player );
	}

	/// <summary>
	/// Forgets every player.
	/// </summary>
	public void Clear()
	{
		windows.Clear();
		prunedAt = double.NegativeInfinity;
	}
}
