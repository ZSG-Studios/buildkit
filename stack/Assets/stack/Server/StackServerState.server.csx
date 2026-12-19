/// <summary>
/// Everything the host keeps for Stack: the policy, the queue of running stacks and per-player state.
/// </summary>
public sealed class StackServerState
{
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
	/// Replaces the rule for whether Sandbox's limits apply to a caller (null: Sandbox's own rule,
	/// multiplayer and not the host). Lets the tests limit the host, which Sandbox never does.
	/// </summary>
	public Func<Connection, bool> SandboxLimitsApply { get; set; }

	/// <summary>
	/// Replaces how copies whose tool went away are counted toward Sandbox's limits (null: Sandbox's
	/// LimitsSystem counts them). Lets the tests see the call.
	/// </summary>
	public Action<Connection, List<GameObject>> CountOrphans { get; set; }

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
	/// Forgets every player whose connection id isn't in <paramref name="connected"/>, stopping their
	/// running stack (what it placed stays). Returns how many were forgotten.
	/// </summary>
	public int Prune( HashSet<Guid> connected )
	{
		var gone = Players.Keys.Where( id => !connected.Contains( id ) ).ToList();
		foreach ( var id in gone )
		{
			Players[id].Active?.Stop();
			Players.Remove( id );
		}

		return gone.Count;
	}
}
