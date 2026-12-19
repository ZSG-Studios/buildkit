//
// Host only. What the host keeps per player between their Blueprint actions.
//

/// <summary>
/// One player's Blueprint state on the host.
/// </summary>
public sealed class BlueprintCaller
{
	/// <summary>
	/// The blueprint they would paste, or null.
	/// </summary>
	public BlueprintClip Clip { get; set; }

	/// <summary>
	/// Their upload in progress.
	/// </summary>
	public BlueprintAssembler Upload { get; private set; } = new();

	/// <summary>
	/// Their running or last paste.
	/// </summary>
	public BlueprintPasteJob Job { get; set; }

	/// <summary>
	/// When their last paste started (RealTime.Now), or a large negative number.
	/// </summary>
	public double LastPaste { get; set; } = -1e9;

	/// <summary>
	/// When their last copy was made (RealTime.Now), or a large negative number.
	/// </summary>
	public double LastCopy { get; set; } = -1e9;

	/// <summary>
	/// When their last upload was started (RealTime.Now), or a large negative number.
	/// </summary>
	public double LastUpload { get; set; } = -1e9;

	/// <summary>
	/// True while one of their pastes is still coming in.
	/// </summary>
	public bool IsPasting => Job is { IsDone: false };
}

/// <summary>
/// Every player's Blueprint state on the host, by connection id.
/// </summary>
public static class BlueprintCallers
{
	static readonly Dictionary<Guid, BlueprintCaller> sessions = new();

	/// <summary>
	/// <paramref name="player"/>'s state, created on first use. Null for no player.
	/// </summary>
	public static BlueprintCaller For( Connection player )
	{
		if ( player is null ) return null;

		if ( !sessions.TryGetValue( player.Id, out var session ) )
		{
			session = new BlueprintCaller();
			sessions[player.Id] = session;
		}

		return session;
	}

	/// <summary>
	/// Drops <paramref name="player"/>'s state, cancelling a paste that is still running.
	/// </summary>
	public static void Forget( Connection player )
	{
		if ( player is null || !sessions.TryGetValue( player.Id, out var session ) ) return;

		if ( session.IsPasting ) session.Job.Cancel();
		sessions.Remove( player.Id );
	}

	/// <summary>
	/// Drops the state of players who have left, cancelling their running pastes. Runs on every copy,
	/// upload and paste, so a departed player's blueprint and paste don't outlive the next action.
	/// </summary>
	public static void Prune()
	{
		foreach ( var id in sessions.Keys.ToList() )
		{
			if ( Connection.Find( id ) is not null ) continue;

			var session = sessions[id];
			if ( session.IsPasting ) session.Job.Cancel();
			sessions.Remove( id );
		}
	}

	/// <summary>
	/// How many players have Blueprint state on the host.
	/// </summary>
	public static int Count() => sessions.Count;

	/// <summary>
	/// Gives the state of a player who is not connected to <paramref name="session"/>, as if they had left.
	/// For tests.
	/// </summary>
	public static void Adopt( Guid id, BlueprintCaller session ) => sessions[id] = session;
}
