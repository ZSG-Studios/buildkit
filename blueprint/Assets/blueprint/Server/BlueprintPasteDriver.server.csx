//
// Host only. The one Blueprint runner of a scene, on its own host-only object that is never networked
// or saved. Every fixed tick it:
// - drops the state of players who left (once a second),
// - sends queued copy downloads, round-robin, within each player's and the server's transfer rate,
// - starts queued pastes, oldest first, while a run slot is free and the tick's read budget allows,
// - steps the running pastes round-robin from a rotating start, within each paste's and the server's
//   object budget (the first paste visited always brings in one root, so a huge root still comes in),
// - sweeps a few undo bundles.
// A paste whose player left is cancelled between steps, as Sandbox's Duplicator stops a paste whose
// spawn context went away.
//

using Sandbox.UI;

/// <summary>
/// Runs every <see cref="BlueprintPasteJob"/> and copy download of a scene under the policy's budgets.
/// </summary>
public sealed class BlueprintPasteDriver : Component
{
	readonly List<BlueprintPasteJob> waiting = new();
	readonly List<BlueprintPasteJob> running = new();
	readonly List<BlueprintCaller> downloads = new();
	readonly BlueprintRate serverSend = new();
	readonly Queue<double> copies = new();
	int cursor;
	int downloadCursor;
	double lastPrune = -1e9;
	float ledgerTime = float.NaN;
	int prepared;
	BlueprintSceneIds sceneIds;

	/// <summary>
	/// The runner of <paramref name="scene"/>, or null when it has none.
	/// </summary>
	public static BlueprintPasteDriver Find( Scene scene )
	{
		if ( !scene.IsValid() ) return null;

		return scene.GetAllComponents<BlueprintPasteDriver>().FirstOrDefault( x => x.IsValid() && !x.GameObject.IsDestroyed );
	}

	/// <summary>
	/// The runner of <paramref name="scene"/>, made on first use. Null without a scene.
	/// </summary>
	public static BlueprintPasteDriver For( Scene scene )
	{
		if ( !scene.IsValid() ) return null;

		var found = Find( scene );
		if ( found is not null ) return found;

		var go = scene.CreateObject( true );
		go.Name = "blueprint runner";
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<BlueprintPasteDriver>();
	}

	/// <summary>
	/// Removes the runner of <paramref name="scene"/> without finishing, cancelling or notifying any of
	/// its pastes. Their players' state still holds them (see <see cref="BlueprintCallers.Forget"/>).
	/// </summary>
	public static void StopAll( Scene scene )
	{
		if ( !scene.IsValid() ) return;

		foreach ( var runner in scene.GetAllComponents<BlueprintPasteDriver>().ToList() )
		{
			// Destroy waits for the end of the frame; emptied now, the runner runs nothing more.
			runner.waiting.Clear();
			runner.running.Clear();
			runner.GameObject.Destroy();
		}
	}

	/// <summary>
	/// How many pastes in <paramref name="scene"/>, of every player, are running (read, or being read,
	/// and coming in). Queued pastes and pastes whose player left don't count.
	/// </summary>
	public static int Running( Scene scene ) => Find( scene )?.RunningCount ?? 0;

	/// <summary>
	/// How many pastes in <paramref name="scene"/> wait in line for a run slot or a read budget.
	/// </summary>
	public static int Queued( Scene scene ) => Find( scene )?.QueuedCount ?? 0;

	/// <summary>
	/// The running pastes whose player is still here.
	/// </summary>
	public int RunningCount => running.Count( x => !x.IsDone && Connection.Find( x.OwnerId ) is not null );

	/// <summary>
	/// The pastes waiting in line.
	/// </summary>
	public int QueuedCount => waiting.Count( x => !x.IsDone );

	/// <summary>
	/// The objects read for pastes so far this tick.
	/// </summary>
	public int PreparedThisTick
	{
		get
		{
			Ledger();
			return prepared;
		}
	}

	/// <summary>
	/// This tick's snapshot of the scene's ids, shared by every paste read in the tick and gathered only
	/// if one of them refers outside itself.
	/// </summary>
	public BlueprintSceneIds SceneIds
	{
		get
		{
			Ledger();
			return sceneIds ??= new BlueprintSceneIds( Scene );
		}
	}

	/// <summary>
	/// Where <paramref name="job"/> stands in line, from 1, or 0 when it isn't waiting.
	/// </summary>
	public int Position( BlueprintPasteJob job ) => waiting.IndexOf( job ) + 1;

	// The read budget is per tick: a new tick (or game time) starts it over.
	void Ledger()
	{
		if ( Time.Now == ledgerTime ) return;

		ledgerTime = Time.Now;
		prepared = 0;
		sceneIds = null;
	}

	/// <summary>
	/// Starts a new tick's read budget.
	/// </summary>
	public void NewTick()
	{
		ledgerTime = Time.Now;
		prepared = 0;
		sceneIds = null;
	}

	/// <summary>
	/// Takes <paramref name="objects"/> from this tick's read budget if it allows them: always for the
	/// first read of a tick, otherwise only within <see cref="BlueprintPolicy.PrepareObjectsPerTick"/>.
	/// </summary>
	public bool TryReserve( int objects )
	{
		Ledger();
		var budget = BlueprintPolicy.Current().PrepareObjectsPerTick;
		if ( budget > 0 && prepared > 0 && prepared + objects > budget ) return false;

		prepared += Math.Max( 1, objects );
		return true;
	}

	/// <summary>
	/// True while the server-wide copy rate (<paramref name="perSecond"/> copies in any one second, 0 for
	/// no cap) has room at <paramref name="now"/>; then counts one copy.
	/// </summary>
	public bool TakeCopySlot( double now, int perSecond )
	{
		while ( copies.Count > 0 && now - copies.Peek() >= 1.0 ) copies.Dequeue();
		if ( perSecond <= 0 ) return true;
		if ( copies.Count >= perSecond ) return false;

		copies.Enqueue( now );
		return true;
	}

	bool HasSlot()
	{
		var max = BlueprintPolicy.Current().MaxRunningPastes;
		return max <= 0 || RunningCount < max;
	}

	/// <summary>
	/// Whether <paramref name="job"/> may be read right now, in the request: nothing waits ahead of it,
	/// a run slot is free and this tick's read budget allows it (which takes it from the budget).
	/// </summary>
	public bool TryStartNow( BlueprintPasteJob job )
	{
		if ( QueuedCount > 0 || !HasSlot() ) return false;
		return TryReserve( job.TotalObjects );
	}

	/// <summary>
	/// Adds a paste that was read in its request to the running pastes.
	/// </summary>
	public void Run( BlueprintPasteJob job )
	{
		if ( job is not null && !running.Contains( job ) ) running.Add( job );
	}

	/// <summary>
	/// Puts an unread paste in line. It is read on a later tick, when a run slot is free and the read
	/// budget allows; a refusal then is sent to its player.
	/// </summary>
	public void Enqueue( BlueprintPasteJob job )
	{
		if ( job is not null && !waiting.Contains( job ) ) waiting.Add( job );
	}

	protected override void OnFixedUpdate() => Tick();

	/// <summary>
	/// One tick: prunes departed players once a second, sends downloads, runs pastes and sweeps undo bundles.
	/// </summary>
	public void Tick()
	{
		var now = RealTime.Now;
		NewTick();

		if ( now - lastPrune >= 1.0 )
		{
			lastPrune = now;
			BlueprintCallers.Prune();
		}

		SendDownloads( now );
		StepPastes();
		BlueprintUndoBundle.Sweep( BlueprintUndoBundle.SweepPerTick );
	}

	/// <summary>
	/// Starts and steps pastes for one tick. Returns how many objects came onto the network.
	/// </summary>
	public int StepPastes()
	{
		var policy = BlueprintPolicy.Current();
		Drop( waiting );
		Drop( running );

		// Oldest first: a paste waits for the one ahead of it, so a big one isn't overtaken forever.
		while ( waiting.Count > 0 && HasSlot() )
		{
			var job = waiting[0];
			if ( !TryReserve( job.TotalObjects ) ) break;

			waiting.RemoveAt( 0 );
			var refused = job.Prepare();
			if ( refused is not null )
			{
				BlueprintRefuse.Send( job.Owner, refused );
				continue;
			}

			running.Add( job );
		}

		if ( running.Count == 0 ) return 0;

		var server = policy.ServerPasteObjectsPerTick <= 0 ? int.MaxValue : policy.ServerPasteObjectsPerTick;
		var perPaste = policy.PasteObjectsPerTick <= 0 ? int.MaxValue : policy.PasteObjectsPerTick;
		var start = cursor % running.Count;
		cursor = start + 1;

		var spent = 0;
		var finished = false;
		for ( var k = 0; k < running.Count; k++ )
		{
			var left = server - spent;
			if ( k > 0 && left <= 0 ) break;

			var job = running[(start + k) % running.Count];
			var budget = new BlueprintPasteBudget
			{
				Roots = Math.Max( 1, policy.PastePerTick ),
				Objects = Math.Min( perPaste, Math.Max( 0, left ) ),
				Release = policy.ReleaseRootsPerTick,
				AtLeastOne = k == 0
			};

			if ( job.Step( budget ) ) finished = true;
			spent += budget.Spent;
		}

		if ( finished )
		{
			foreach ( var job in running )
			{
				if ( job.IsDone ) Notify( job );
			}

			running.RemoveAll( x => x.IsDone );
		}

		return spent;
	}

	// Removes finished pastes and cancels those whose player left.
	static void Drop( List<BlueprintPasteJob> jobs )
	{
		for ( var i = jobs.Count - 1; i >= 0; i-- )
		{
			var job = jobs[i];
			if ( !job.IsDone && Connection.Find( job.OwnerId ) is not null ) continue;

			if ( !job.IsDone ) job.Cancel();
			jobs.RemoveAt( i );
		}
	}

	static void Notify( BlueprintPasteJob job )
	{
		if ( job.IsCancelled || job.Owner is null ) return;

		Notices.SendLocalizedNotice( job.Owner, "check_circle", BlueprintLook.Accent, "#blueprint.pasted",
			new Dictionary<string, string> { { "count", job.Total.ToString() } }, 3 );
	}

	/// <summary>
	/// Sends queued download chunks: round-robin over the players with one waiting, one chunk per player
	/// per turn, carrying on from the player after the last one served, while that player's rate and the
	/// server's rate both have room. Returns how many characters went.
	/// </summary>
	public int SendDownloads( double now )
	{
		BlueprintCallers.Downloading( downloads );
		if ( downloads.Count == 0 ) return 0;

		var policy = BlueprintPolicy.Current();
		var perPlayer = policy.TransferCharsPerSecond;
		var serverRate = policy.ServerTransferCharsPerSecond;
		var chunk = Math.Max( 1, policy.ChunkChars );

		// A player may burst a quarter second of their rate, the server a tenth of a second of its own,
		// each plus one chunk so no rate is lost to rounding when a tick's share is smaller than a chunk.
		if ( serverRate > 0 ) serverSend.Refill( now, serverRate, serverRate * 0.1 + chunk );
		foreach ( var caller in downloads )
		{
			if ( perPlayer > 0 ) caller.Download.Rate.Refill( now, perPlayer, perPlayer * 0.25 + chunk );
		}

		var count = downloads.Count;
		var start = downloadCursor % count;

		var sent = 0;
		var progress = true;
		while ( progress )
		{
			progress = false;
			for ( var k = 0; k < count; k++ )
			{
				var download = downloads[(start + k) % count].Download;
				if ( !download.IsActive ) continue;

				var length = download.NextLength;
				if ( serverRate > 0 && serverSend.Tokens < length ) return sent;
				if ( perPlayer > 0 && !download.Rate.TrySpend( length ) ) continue;
				if ( serverRate > 0 ) serverSend.TrySpend( length );

				sent += download.SendNext();
				progress = true;

				// The next turn starts after this player, so turns go round even across ticks.
				downloadCursor = start + k + 1;
			}
		}

		return sent;
	}
}
