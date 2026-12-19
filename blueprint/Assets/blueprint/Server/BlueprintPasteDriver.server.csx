//
// Host only. The one Blueprint runner of a scene, on its own host-only object that is never networked
// or saved. Every fixed tick it:
// - drops the state of players who left (once a second),
// - sends queued copy downloads, round-robin, within each player's and the server's transfer rate,
// - goes on reading the pastes being read, oldest first, then starts queued pastes, oldest first,
//   while a run slot is free and the tick's read budget and the server's read rate allow,
// - steps the running pastes round-robin from a rotating start, within each paste's and the server's
//   object budget (the first paste visited always brings in one root, so a huge root still comes in),
// - sweeps a few undo bundles.
// A paste whose player left is cancelled between steps, as Sandbox's Duplicator stops a paste whose
// spawn context went away. The read budget starts over only at a fixed tick (NewTick), never with the
// frame, so paste requests arriving in several frames of one tick share one budget.
//

using Sandbox.UI;

/// <summary>
/// Runs every <see cref="BlueprintPasteJob"/> and copy download of a scene under the policy's budgets.
/// </summary>
public sealed class BlueprintPasteDriver : Component
{
	/// <summary>
	/// Seconds one index of the scene's joints is shared by every connected copy before it is built again.
	/// </summary>
	public const double JointLinksMaxAge = 1.0;

	readonly List<BlueprintPasteJob> waiting = new();
	readonly List<BlueprintPasteJob> running = new();
	readonly List<BlueprintCaller> downloads = new();
	readonly BlueprintRate serverSend = new();
	readonly BlueprintRate serverRead = new();
	readonly BlueprintRate copyObjects = new();
	readonly Queue<double> copies = new();
	int cursor;
	int downloadCursor;
	double lastPrune = -1e9;
	int prepared;
	BlueprintSceneIds sceneIds;
	Dictionary<GameObject, List<GameObject>> jointLinks;
	double jointLinksAt = -1e9;
	int jointCount = -1;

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
	/// Removes the runner of <paramref name="scene"/>, cancelling every paste it holds, queued or running
	/// (what they made is removed), without notifying anyone. Their players are free to paste again.
	/// </summary>
	public static void StopAll( Scene scene )
	{
		if ( !scene.IsValid() ) return;

		foreach ( var runner in scene.GetAllComponents<BlueprintPasteDriver>().ToList() )
		{
			foreach ( var job in runner.waiting ) job.Cancel();
			foreach ( var job in runner.running ) job.Cancel();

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
	/// True while <paramref name="job"/> is queued or running here.
	/// </summary>
	public bool Holds( BlueprintPasteJob job ) => job is not null && (running.Contains( job ) || waiting.Contains( job ));

	/// <summary>
	/// The objects read for pastes so far this tick.
	/// </summary>
	public int PreparedThisTick => prepared;

	/// <summary>
	/// The snapshot of the scene's ids shared by every paste this runner reads, gathered only if one of
	/// them refers outside itself, and taken again once it is <see cref="BlueprintSceneIds.MaxAge"/> old
	/// (or, at most once per tick, when a paste refers to an id it doesn't know).
	/// </summary>
	public BlueprintSceneIds SceneIds
	{
		get
		{
			if ( sceneIds is null || (sceneIds.Walks > 0 && RealTime.Now - sceneIds.GatheredAt > BlueprintSceneIds.MaxAge) )
				sceneIds = new BlueprintSceneIds( Scene );

			return sceneIds;
		}
	}

	/// <summary>
	/// How many times this runner indexed the scene's joints: tests use it to check copies share one index.
	/// </summary>
	public int JointLinkBuilds { get; private set; }

	/// <summary>
	/// The scene's joint index (<see cref="BlueprintSelector.JointLinks"/>), shared by every connected
	/// copy. It is built again once it is <see cref="JointLinksMaxAge"/> seconds old, or sooner when the
	/// scene's joint count changed (counting allocates nothing). Live joints are also found through their
	/// physics bodies, so the index only has to catch joints too new for that.
	/// </summary>
	public Dictionary<GameObject, List<GameObject>> JointLinks()
	{
		var count = Scene.GetAllComponents<Joint>().Count();
		if ( jointLinks is null || count != jointCount || RealTime.Now - jointLinksAt >= JointLinksMaxAge )
		{
			jointLinks = BlueprintSelector.JointLinks( Scene );
			jointLinksAt = RealTime.Now;
			jointCount = count;
			JointLinkBuilds++;
		}

		return jointLinks;
	}

	/// <summary>
	/// Where <paramref name="job"/> stands in line, from 1, or 0 when it isn't waiting.
	/// </summary>
	public int Position( BlueprintPasteJob job ) => waiting.IndexOf( job ) + 1;

	/// <summary>
	/// Starts a new tick's read budget. The runner calls it each fixed tick, and only then: frames in
	/// between don't start it over.
	/// </summary>
	public void NewTick()
	{
		prepared = 0;
		sceneIds?.NewTick();
	}

	/// <summary>
	/// Takes <paramref name="objects"/> from this tick's read budget if it allows them (always for the
	/// first read of a tick, otherwise only within <see cref="BlueprintPolicy.PrepareObjectsPerTick"/>)
	/// and the server's read rate has them (<see cref="BlueprintPolicy.ServerReadObjectsPerSecond"/>).
	/// </summary>
	public bool TryReserve( int objects )
	{
		var policy = BlueprintPolicy.Current();
		var budget = policy.PrepareObjectsPerTick;
		if ( budget > 0 && prepared > 0 && prepared + objects > budget ) return false;

		var rate = policy.ServerReadObjectsPerSecond;
		if ( rate > 0 )
		{
			var capacity = Math.Max( rate, policy.MaxTotalObjects );
			serverRead.Refill( RealTime.Now, rate, capacity );
			if ( !serverRead.TrySpend( Math.Min( Math.Max( 1, objects ), capacity ) ) ) return false;
		}

		prepared += Math.Max( 1, objects );
		return true;
	}

	/// <summary>
	/// The objects the server's read rate has left now.
	/// </summary>
	public double ReadAllowance()
	{
		var policy = BlueprintPolicy.Current();
		var rate = policy.ServerReadObjectsPerSecond;
		if ( rate <= 0 ) return double.PositiveInfinity;

		serverRead.Refill( RealTime.Now, rate, Math.Max( rate, policy.MaxTotalObjects ) );
		return serverRead.Tokens;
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

	/// <summary>
	/// Takes <paramref name="objects"/> root objects from the server-wide copy rate
	/// (<see cref="BlueprintPolicy.CopyObjectsPerSecondTotal"/>) at <paramref name="now"/>, if it has them.
	/// </summary>
	public bool TakeCopyObjects( double now, int objects )
	{
		var policy = BlueprintPolicy.Current();
		var rate = policy.CopyObjectsPerSecondTotal;
		if ( rate <= 0 ) return true;

		var capacity = Math.Max( rate, policy.MaxObjects );
		copyObjects.Refill( now, rate, capacity );
		return copyObjects.TrySpend( Math.Min( Math.Max( 1, objects ), capacity ) );
	}

	bool HasSlot()
	{
		var max = BlueprintPolicy.Current().MaxRunningPastes;
		return max <= 0 || RunningCount < max;
	}

	// Whether this tick may still read anything: the tick's budget isn't spent and the server's rate has some left.
	bool CanRead()
	{
		var budget = BlueprintPolicy.Current().PrepareObjectsPerTick;
		if ( budget > 0 && prepared >= budget ) return false;
		return ReadAllowance() >= 1;
	}

	// A paste that started reading and hasn't finished: it reads before anything new starts.
	bool AnyReading() => running.Any( x => x.IsReading );

	/// <summary>
	/// Whether <paramref name="job"/> may start right now, in the request: nothing waits ahead of it or is
	/// still being read, a run slot is free and this tick may still read. The caller then hands it to
	/// <see cref="Run"/> and reads what the budget allows with <see cref="BlueprintPasteJob.PrepareStep"/>.
	/// </summary>
	public bool TryStartNow( BlueprintPasteJob job )
	{
		if ( job is null || QueuedCount > 0 || AnyReading() || !HasSlot() ) return false;
		return CanRead();
	}

	/// <summary>
	/// Adds a paste, read or being read, to the running pastes.
	/// </summary>
	public void Run( BlueprintPasteJob job )
	{
		if ( job is not null && !running.Contains( job ) ) running.Add( job );
	}

	/// <summary>
	/// Puts an unread paste in line. It is read on later ticks, when a run slot is free and the read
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
	/// Reads, starts and steps pastes for one tick. Returns how many objects came onto the network.
	/// </summary>
	public int StepPastes()
	{
		var policy = BlueprintPolicy.Current();
		Drop( waiting );
		Drop( running );

		// Oldest first: pastes being read go on before queued ones start, and a read that doesn't fit stops
		// reading for the tick, so a big group isn't overtaken by small ones forever.
		var blocked = false;
		foreach ( var job in running.ToList() )
		{
			if ( !job.IsReading ) continue;
			if ( !ReadMore( job ) )
			{
				blocked = true;
				break;
			}
		}

		while ( !blocked && waiting.Count > 0 && HasSlot() && CanRead() )
		{
			var job = waiting[0];
			waiting.RemoveAt( 0 );
			running.Add( job );
			if ( !ReadMore( job ) ) blocked = true;
		}

		running.RemoveAll( x => x.IsDone && x.IsCancelled );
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

	// Reads what this tick allows of a paste. True when it is all read or was refused (the refusal goes to
	// its player), false when it has to wait for the next tick.
	bool ReadMore( BlueprintPasteJob job )
	{
		var refused = job.PrepareStep( this );
		if ( refused is not null )
		{
			BlueprintRefuse.Send( job.Owner, refused );
			return true;
		}

		return job.IsPrepared;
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
