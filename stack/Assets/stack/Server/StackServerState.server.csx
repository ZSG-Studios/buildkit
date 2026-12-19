/// <summary>
/// Everything the host keeps for Stack: the policy, the queue of running stacks and per-player state.
/// </summary>
public sealed class StackServerState
{
	readonly List<StackJob> tickBuffer = new();
	readonly List<Guid> pruneBuffer = new();
	readonly HashSet<Guid> connectedBuffer = new();
	readonly List<GameObject> departed = new();

	/// <summary>
	/// The limits.
	/// </summary>
	public StackPolicy Policy { get; set; } = new();

	/// <summary>
	/// Stacks still being placed, oldest first.
	/// </summary>
	public List<StackJob> Queue { get; set; } = new();

	/// <summary>
	/// Per-player state, by connection id.
	/// </summary>
	public Dictionary<Guid, StackPlayerState> Players { get; set; } = new();

	/// <summary>
	/// Where the next tick starts handing out the server-wide spawn budget: the index in
	/// <see cref="Queue"/> of the first stack not served last tick.
	/// </summary>
	public int Cursor { get; set; }

	/// <summary>
	/// When the tick last forgot departed players (<see cref="StackServerHost.PruneEvery"/>).
	/// </summary>
	public float LastPrune { get; set; } = float.NegativeInfinity;

	/// <summary>
	/// How many stacked copies were recorded with <see cref="AddCopy"/> and not yet seen gone: never
	/// below the real count, so a check against it can only be too strict, and
	/// <see cref="AliveTotal"/> corrects it.
	/// </summary>
	public int Tracked { get; set; }

	/// <summary>
	/// Replaces the rule for whether Sandbox's limits apply to a caller (null: Sandbox's own rule,
	/// multiplayer and not the host). Lets the tests limit the host, which Sandbox never does.
	/// </summary>
	public Func<Connection, bool> SandboxLimitsApply { get; set; }

	/// <summary>
	/// Replaces how placed copies are counted toward Sandbox's limits (null: Sandbox's LimitsSystem
	/// counts them). Lets the tests see the call.
	/// </summary>
	public Action<Connection, List<GameObject>> CountCopies { get; set; }

	/// <summary>
	/// The state for <paramref name="player"/>, created on first use.
	/// </summary>
	public StackPlayerState For( Connection player )
	{
		if ( !Players.TryGetValue( player.Id, out var state ) )
		{
			state = new StackPlayerState();
			Players[player.Id] = state;
		}

		return state;
	}

	/// <summary>
	/// Records a new copy of <paramref name="player"/>'s, for their total and the server's.
	/// </summary>
	public void AddCopy( StackPlayerState player, GameObject copy )
	{
		player.Copies.Add( copy );
		Tracked++;
	}

	/// <summary>
	/// Stacked copies that still exist, of every player, including those who left. Walks every
	/// recorded copy (drops the gone ones), so the host calls it only when <see cref="Tracked"/> says
	/// a limit may be reached.
	/// </summary>
	public int AliveTotal()
	{
		Walks++;
		var total = 0;
		foreach ( var player in Players.Values )
			total += player.Alive();

		departed.RemoveAll( go => !go.IsValid() );
		total += departed.Count;
		Tracked = total;
		return total;
	}

	/// <summary>
	/// <see cref="AliveTotal"/> at most once per <paramref name="now"/>: a second call at the same time
	/// (the same tick) returns <see cref="Tracked"/>, which is the walked total plus every copy added
	/// since, so it is never too low. Many requests in one tick then walk the copies once.
	/// </summary>
	public int AliveTotalAt( float now )
	{
		if ( now == LastWalk ) return Tracked;

		LastWalk = now;
		return AliveTotal();
	}

	/// <summary>
	/// When <see cref="AliveTotalAt"/> last walked the copies (NaN: never).
	/// </summary>
	public float LastWalk { get; set; } = float.NaN;

	/// <summary>
	/// How many times the recorded copies were walked (<see cref="AliveTotal"/>), for tests and diagnostics.
	/// </summary>
	public int Walks { get; set; }

	/// <summary>
	/// Copies of players who left, still counted toward the server's total while they exist.
	/// </summary>
	public IReadOnlyList<GameObject> Departed() => departed;

	/// <summary>
	/// The queue copied into a list reused every tick, so stepping can change the queue.
	/// </summary>
	public List<StackJob> QueueSnapshot()
	{
		tickBuffer.Clear();
		tickBuffer.AddRange( Queue );
		return tickBuffer;
	}

	/// <summary>
	/// The ids in <paramref name="connections"/>, in a set reused on every call.
	/// </summary>
	public HashSet<Guid> Connected( IEnumerable<Connection> connections )
	{
		connectedBuffer.Clear();
		foreach ( var connection in connections )
			if ( connection is not null ) connectedBuffer.Add( connection.Id );

		return connectedBuffer;
	}

	/// <summary>
	/// Forgets every player whose connection id isn't in <paramref name="connected"/>, stopping their
	/// running stack (what it placed stays, and still counts toward the server's total). Returns how
	/// many were forgotten.
	/// </summary>
	public int Prune( HashSet<Guid> connected )
	{
		departed.RemoveAll( go => !go.IsValid() );

		pruneBuffer.Clear();
		foreach ( var id in Players.Keys )
			if ( !connected.Contains( id ) ) pruneBuffer.Add( id );

		foreach ( var id in pruneBuffer )
		{
			var player = Players[id];
			player.Active?.Stop();
			departed.AddRange( player.Copies );
			Players.Remove( id );
		}

		return pruneBuffer.Count;
	}

	/// <summary>
	/// Forgets every player, the copies of players who left, the server count, the tick cursor and
	/// when the last prune and walk ran. The queue and the policy are left alone.
	/// </summary>
	public void ForgetPlayers()
	{
		Players.Clear();
		departed.Clear();
		Tracked = 0;
		Cursor = 0;
		LastPrune = float.NegativeInfinity;
		LastWalk = float.NaN;
	}
}
