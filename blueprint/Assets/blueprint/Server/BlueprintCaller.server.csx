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
	/// How fast their upload chunks may arrive: refilled at the policy's transfer rate.
	/// </summary>
	public BlueprintRate UploadRate { get; private set; } = new();

	/// <summary>
	/// The copy on its way back to them.
	/// </summary>
	public BlueprintDownload Download { get; private set; } = new();

	/// <summary>
	/// Their running or last copy, being serialized in the runner's Copy lane.
	/// </summary>
	public BlueprintCopyJob CopyJob { get; set; }

	/// <summary>
	/// Their running, queued or last paste.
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
	/// How many objects their pastes may still make the host read: refilled at the policy's
	/// <see cref="BlueprintPolicy.ReadObjectsPerMinute"/>.
	/// </summary>
	public BlueprintRate ReadRate { get; private set; } = new();

	/// <summary>
	/// True while one of their pastes is queued or still coming in. A paste whose runner is gone (the
	/// scene changed, or the runner was removed) can never finish: it is cancelled here, and they are free.
	/// </summary>
	public bool IsPasting
	{
		get
		{
			var job = Job;
			if ( job is not { IsDone: false } ) return false;
			if ( !job.IsOrphaned ) return true;

			job.Cancel();
			// Removal callbacks can install another paste during cancellation.
			if ( Job == job ) Job = null;
			return Job is { IsDone: false };
		}
	}

	/// <summary>
	/// Takes <paramref name="objects"/> from what their pastes may make the host read at
	/// <paramref name="now"/> (<see cref="BlueprintPolicy.ReadObjectsPerMinute"/>, 0 for no limit). A
	/// blueprint bigger than the whole allowance takes it all once it is full. Returns whether it did.
	/// </summary>
	public bool TakeReads( double now, int objects )
	{
		var perMinute = BlueprintPolicy.Current().ReadObjectsPerMinute;
		if ( perMinute <= 0 ) return true;

		ReadRate.Refill( now, perMinute / 60.0, perMinute );
		return ReadRate.TrySpend( Math.Min( Math.Max( 1, objects ), perMinute ) );
	}

	/// <summary>
	/// The blueprint characters the host keeps for them: the held blueprint and the upload coming in.
	/// </summary>
	public long HeldChars => (long)(Clip?.Data?.Text?.Length ?? 0) + Upload.ReservedChars;

	/// <summary>
	/// Ends whatever they have running: a queued or running paste is cancelled, the copy being made is
	/// dropped, and the upload and download are dropped.
	/// </summary>
	public void Stop()
	{
		if ( IsPasting ) Job.Cancel();
		CopyJob?.Stop();
		Upload.Reset();
		Download.Reset();
	}
}

/// <summary>
/// Every player's Blueprint state on the host, by connection id.
/// </summary>
public static class BlueprintCallers
{
	static readonly Dictionary<Guid, BlueprintCaller> sessions = new();

	internal static void DropUpload( Connection caller )
	{
		if ( caller is not null && sessions.TryGetValue( caller.Id, out var session ) ) session.Upload.Reset();
	}

	// A replacement runner may already own this caller's next job.
	internal static void DetachPastes( object token )
	{
		foreach ( var session in sessions.Values )
		{
			if ( session.Job?.CanDetach( token ) == true ) session.Job = null;
		}
	}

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
	/// Drops <paramref name="player"/>'s state, cancelling a paste that is still queued or running.
	/// </summary>
	public static void Forget( Connection player )
	{
		if ( player is null || !sessions.TryGetValue( player.Id, out var session ) ) return;

		session.Stop();
		sessions.Remove( player.Id );
	}

	/// <summary>
	/// Drops the state of players who have left, cancelling their pastes and transfers. Runs on every
	/// copy, upload and paste, and once a second from the paste driver, so a departed player's
	/// blueprint doesn't stay in memory. Returns how many were dropped.
	/// </summary>
	public static int Prune()
	{
		List<Guid> gone = null;
		foreach ( var id in sessions.Keys )
		{
			if ( Connection.Find( id ) is not null ) continue;

			gone ??= new List<Guid>();
			gone.Add( id );
		}

		if ( gone is null ) return 0;

		foreach ( var id in gone )
		{
			sessions[id].Stop();
			sessions.Remove( id );
		}

		return gone.Count;
	}

	/// <summary>
	/// How many players have Blueprint state on the host.
	/// </summary>
	public static int Count() => sessions.Count;

	/// <summary>
	/// The blueprint characters the host keeps for every player but <paramref name="except"/>: held
	/// blueprints and uploads coming in.
	/// </summary>
	public static long HeldChars( BlueprintCaller except = null )
	{
		long total = 0;
		foreach ( var session in sessions.Values )
		{
			if ( session != except ) total += session.HeldChars;
		}

		return total;
	}

	/// <summary>
	/// How many players other than <paramref name="except"/> have an upload coming in.
	/// </summary>
	public static int Uploading( BlueprintCaller except = null )
	{
		var count = 0;
		foreach ( var session in sessions.Values )
		{
			if ( session != except && session.Upload.IsActive ) count++;
		}

		return count;
	}

	/// <summary>
	/// Fills <paramref name="into"/> with every player's state that has a download waiting, in a
	/// stable order while nobody joins or leaves, and returns it. Allocates nothing.
	/// </summary>
	public static List<BlueprintCaller> Downloading( List<BlueprintCaller> into )
	{
		into.Clear();
		foreach ( var session in sessions.Values )
		{
			if ( session.Download.IsActive ) into.Add( session );
		}

		return into;
	}

	/// <summary>
	/// Gives the state of a player who is not connected to <paramref name="session"/>, as if they had left.
	/// For tests.
	/// </summary>
	public static void Adopt( Guid id, BlueprintCaller session ) => sessions[id] = session;

	/// <summary>
	/// Drops the state of the player with <paramref name="id"/> without stopping anything. For tests.
	/// </summary>
	public static void Release( Guid id ) => sessions.Remove( id );
}
