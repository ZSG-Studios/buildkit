//
// Host only. The one Blueprint runner of a scene, on its own host-only object that is never networked
// or saved. Every fixed step it:
// - drops the state of players who left (once a second),
// - sends queued copy downloads, round-robin, within each player's and the server's transfer rate,
// - removes queued roots of undone or cancelled pastes (BlueprintRemoval) in the Removal lane, then
//   sweeps undo bundles in what is left of that lane,
// - makes copies in the Copy lane (BlueprintCopyJob): a slice of each player's copy per step, within
//   CopyMsPerTick,
// - runs pastes in the Paste lane: turns go round by owner (BlueprintOwnerRing), and each turn is one
//   item of that owner's paste: one walk batch, one read slice, one batch of roots brought onto the
//   network, the constraint switch-on, or one re-send batch. Items run while the lane has time, the
//   tick's read budget and the server's read rate allow reads, and fewer than
//   ServerPasteObjectsPerTick objects came onto the network this step.
// All three lanes do nothing on a catch-up step (the engine running a second step in one frame). A
// paste or copy whose player left is cancelled between steps, as Sandbox's Duplicator stops a paste
// whose spawn context went away. The read budget starts over only at a fixed tick (NewTick), never
// with the frame.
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

	/// <summary>
	/// The most undo-bundle roots swept per step, in batches of <see cref="SweepBatch"/> within the
	/// Removal lane's leftover time.
	/// </summary>
	public const int SweepPerTick = BlueprintUndoBundle.SweepPerTick;

	/// <summary>
	/// Undo-bundle roots checked between two looks at the Removal lane's time.
	/// </summary>
	public const int SweepBatch = 16;

	/// <summary>
	/// Removing at least this many roots in one hand-over tells their owner with the 'removing' notice.
	/// </summary>
	public const int RemovingNotice = 32;

	readonly List<BlueprintPasteJob> waiting = new();
	readonly object runnerToken = new();
	readonly List<BlueprintPasteJob> running = new();
	readonly List<BlueprintCopyJob> copying = new();
	readonly List<BlueprintCaller> downloads = new();
	readonly BlueprintRate serverSend = new();
	readonly BlueprintRate serverRead = new();
	readonly BlueprintRate copyObjects = new();
	readonly Queue<double> copies = new();
	readonly BlueprintTickBudget paste = new() { Name = "blueprint paste" };
	readonly BlueprintTickBudget copy = new() { Name = "blueprint copy" };
	readonly BlueprintTickBudget removal = new() { Name = "blueprint removal" };
	readonly BlueprintOwnerRing ring = new();
	readonly Dictionary<Guid, List<BlueprintPasteJob>> byOwner = new();
	readonly Dictionary<BlueprintPasteJob, BlueprintPasteBudget> stepBudgets = new();
	readonly List<List<BlueprintPasteJob>> spareLists = new();
	Guid blockedOwner;
	int downloadCursor;
	double lastPrune = -1e9;
	int prepared;
	int budgetStamp;
	System.IDisposable startHook;
	System.IDisposable finishHook;
	int stale;
	double fixedStart = double.NaN;
	double completedMs = double.NaN;
	bool fixedOpen;
	bool sampled;
	public double FixedGapMs { get; private set; } = double.NaN;
	public double PreviousFixedMs { get; private set; } = double.NaN;
	public double BeforeDriverMs { get; private set; } = double.NaN;
	public double PredictedSliceMs { get; private set; }
	double interval;
	double stepStart;

	// Share real costs by stage across owners. Keep only this window and its immediate predecessor.
	const int ReadStage = 0;
	const int WarmStage = 1;
	const int SpawnStage = 2;
	const int EnableStage = 3;
	const int ReleaseStage = 4;
	readonly double[] sliceCost = new double[5];
	readonly int[] measuredAt = new int[5];
	BlueprintSceneIds sceneIds;
	Dictionary<GameObject, List<GameObject>> jointLinks;
	double jointLinksAt = -1e9;
	int jointCount = -1;

	/// <summary>
	/// The Paste lane: reads, roots brought in, constraint switch-ons and re-sends, within
	/// <see cref="BlueprintPolicy.PasteMsPerTick"/> per step.
	/// </summary>
	public BlueprintTickBudget Paste => paste;

	/// <summary>
	/// The Copy lane: copies serialized a slice of roots at a time, within
	/// <see cref="BlueprintPolicy.CopyMsPerTick"/> per step.
	/// </summary>
	public BlueprintTickBudget Copy => copy;

	/// <summary>
	/// The Removal lane: queued roots removed and undo bundles swept, within
	/// <see cref="BlueprintPolicy.RemovalMsPerTick"/> per step. An undo's burst draws from it too.
	/// </summary>
	public BlueprintTickBudget Removal => removal;

	/// <summary>
	/// The owners with pastes held here, in turn order.
	/// </summary>
	public BlueprintOwnerRing Owners => ring;

	/// <summary>
	/// Objects brought onto the network in the last <see cref="StepPastes()"/>.
	/// </summary>
	public int SpawnedThisStep { get; private set; }

	/// <summary>
	/// Turns that did an item in the last <see cref="StepPastes()"/>.
	/// </summary>
	public int TurnsThisStep { get; private set; }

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
		var driver = go.AddComponent<BlueprintPasteDriver>();

		// Until its first step, a new runner's lanes already hold the policy's limits.
		var policy = BlueprintPolicy.Current();
		driver.removal.Begin( policy.RemovalMsPerTick, false );
		driver.copy.Begin( policy.CopyMsPerTick, false );
		driver.paste.Begin( policy.PasteMsPerTick, false );
		return driver;
	}

	/// <summary>
	/// Removes the runner of <paramref name="scene"/>, cancelling every paste it holds, queued or running
	/// (what they made is removed), and removing everything the removal queue still holds, without
	/// notifying anyone. Their players are free to paste again. Scene end and tests.
	/// </summary>
	public static void StopAll( Scene scene )
	{
		if ( !scene.IsValid() ) return;

		foreach ( var runner in scene.GetAllComponents<BlueprintPasteDriver>().ToList() )
		{
			foreach ( var job in runner.waiting ) job.Cancel();
			foreach ( var job in runner.running ) job.Cancel();
			foreach ( var job in runner.copying ) job.Stop();

			// Destroy waits for the end of the frame; emptied now, the runner runs nothing more.
			runner.waiting.Clear();
			runner.running.Clear();
			runner.copying.Clear();
			runner.ring.Clear();
			runner.stepBudgets.Clear();
			runner.blockedOwner = Guid.Empty;
			runner.GameObject.Destroy();
		}

		BlueprintRemoval.Flush();
	}

	/// <summary>
	/// Every batch shares the removal clock and object window, including a single root.
	/// Take makes pending roots inert immediately and drains only what fits.
	/// </summary>
	public static int RemoveRoots( Scene scene, IReadOnlyList<GameObject> roots, Guid owner, bool neverNetworked )
	{
		if ( roots is null || roots.Count == 0 ) return 0;

		var policy = BlueprintPolicy.Current();
		var driver = For( scene );
		var taken = BlueprintRemoval.Take( roots, owner, driver?.removal, policy.RemoveObjectsPerTick );
		if ( taken >= RemovingNotice && Connection.Find( owner ) is { } player )
		{
			Notices.SendLocalizedNotice( player, "delete_sweep", BlueprintLook.Accent, "#blueprint.notice.removing",
				new Dictionary<string, string> { { "count", taken.ToString() } }, 3 );
		}

		return taken;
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
	public int RunningCount => CountRunning();

	/// <summary>
	/// The pastes waiting in line.
	/// </summary>
	public int QueuedCount => CountQueued();

	// Plain loops, not LINQ: these run every turn of every step.
	int CountRunning()
	{
		var count = 0;
		for ( var i = 0; i < running.Count; i++ )
		{
			var job = running[i];
			if ( !job.IsDone && BlueprintOwners.Connected( job.OwnerId ) ) count++;
		}

		return count;
	}

	int CountQueued()
	{
		var count = 0;
		for ( var i = 0; i < waiting.Count; i++ )
		{
			if ( !waiting[i].IsDone ) count++;
		}

		return count;
	}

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
		// Only a fresh cache needs a separate count. A rebuild counts as it indexes.
		if ( jointLinks is null || RealTime.Now - jointLinksAt >= JointLinksMaxAge ||
			Scene.GetAllComponents<Joint>().Count() != jointCount )
		{
			int count = 0;
			jointLinks = BlueprintSelector.BuildJointLinks( Scene, out count );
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
	/// Takes <paramref name="objects"/> from this tick's read budget if it allows them: the Paste lane has
	/// time left, the tick's count allows them (always for the first read of a tick, otherwise only within
	/// <see cref="BlueprintPolicy.PrepareObjectsPerTick"/>) and the server's read rate has them
	/// (<see cref="BlueprintPolicy.ServerReadObjectsPerSecond"/>).
	/// </summary>
	public bool TryReserve( int objects )
	{
		if ( !paste.Has() ) return false;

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

	/// <summary>
	/// Whether a queued paste may start now: a run slot (<see cref="BlueprintPolicy.MaxRunningPastes"/>) is free.
	/// </summary>
	public bool HasSlot()
	{
		var max = BlueprintPolicy.Current().MaxRunningPastes;
		return max <= 0 || RunningCount < max;
	}

	// Whether this tick may still read anything: the tick's budget isn't spent and the server's rate has some left.
	bool CanRead()
	{
		if ( !paste.Has() ) return false;

		var budget = BlueprintPolicy.Current().PrepareObjectsPerTick;
		if ( budget > 0 && prepared >= budget ) return false;
		return ReadAllowance() >= 1;
	}

	/// <summary>
	/// Adds a paste, read or being read, to the running pastes.
	/// </summary>
	public void Run( BlueprintPasteJob job )
	{
		if ( job is null || running.Contains( job ) ) return;

		waiting.Remove( job );
		running.Add( job );
	}

	/// <summary>
	/// Puts an unread paste in line. Nothing is read in the request: it starts on a later step, on its
	/// owner's turn, when a run slot is free and the read budget allows; a refusal then is sent to its player.
	/// </summary>
	public void Enqueue( BlueprintPasteJob job )
	{
		if ( job is null || waiting.Contains( job ) || running.Contains( job ) ) return;
		job.RunnerToken = runnerToken;
		waiting.Add( job );
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();
		HookSample();
	}

	void HookSample()
	{
		if ( !Networking.IsHost || startHook is not null ) return;
		startHook = Scene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, -10000, StartFixed,
			"BlueprintPasteDriver", "Start fixed sample" );
		finishHook = Scene.AddHook( GameObjectSystem.Stage.FinishFixedUpdate, 10000, FinishFixed,
			"BlueprintPasteDriver", "Finish fixed sample" );
	}

	void StartFixed()
	{
		var now = BlueprintClock.Now();
		// Consume a completed pair once. A missed finish or driver callback invalidates history.
		var fresh = !fixedOpen && double.IsFinite( completedMs ) && now >= fixedStart + completedMs;
		FixedGapMs = fresh ? now - fixedStart : double.NaN;
		PreviousFixedMs = fresh ? completedMs : double.NaN;
		completedMs = double.NaN;
		BeforeDriverMs = double.NaN;
		fixedStart = now;
		fixedOpen = true;
		sampled = false;
	}

	void FinishFixed()
	{
		var now = BlueprintClock.Now();
		completedMs = fixedOpen && sampled && now >= fixedStart ? now - fixedStart : double.NaN;
		fixedOpen = false;
	}

	void StopSampling()
	{
		startHook?.Dispose();
		startHook = null;
		finishHook?.Dispose();
		finishHook = null;
		fixedOpen = false;
		sampled = false;
		fixedStart = double.NaN;
		completedMs = double.NaN;
		FixedGapMs = double.NaN;
		PreviousFixedMs = double.NaN;
		BeforeDriverMs = double.NaN;
		PredictedSliceMs = 0;
		for ( var i = 0; i < sliceCost.Length; i++ ) sliceCost[i] = 0;
	}

	protected override void OnDisabled()
	{
		StopSampling();
		base.OnDisabled();
	}

	protected override void OnDestroy()
	{
		StopSampling();
		// Stop releases only a matching session.CopyJob. Avoid Cancel here because
		// removing a large paste can create another runner during teardown.
		foreach ( var job in copying ) job.Stop();
		BlueprintCallers.DetachPastes( runnerToken );
		base.OnDestroy();
	}

	protected override void OnFixedUpdate()
	{
		var meter = BlueprintTickMeter.State();
		var catchUp = BlueprintTickMeter.BeginTick( Time.Delta * 1000.0 );
		var fresh = fixedOpen && !sampled && meter.TickStart >= fixedStart;
		// A scene hook is a delegate, which a script reload kills. This override survives one, so it hooks
		// again when the sample stops arriving; without it every lane would skip for good.
		if ( fresh ) stale = 0;
		else if ( ++stale >= 3 )
		{
			StopSampling();
			HookSample();
			stale = 0;
		}
		BeforeDriverMs = fresh ? meter.TickStart - fixedStart : double.NaN;
		sampled = true;
		try
		{
			Tick( catchUp || !fresh, meter.IntervalMs, FixedGapMs, PreviousFixedMs, fixedStart );
		}
		finally
		{
			BlueprintTickMeter.EndTick();
		}
	}

	/// <summary>
	/// One ordinary step (not a catch-up one). See <see cref="Tick( bool )"/>.
	/// </summary>
	public void Tick() => Tick( false );

	/// <summary>
	/// One step: prunes departed players once a second, sends downloads, removes queued roots and sweeps
	/// undo bundles in the Removal lane, makes copies in the Copy lane, then runs pastes in the Paste
	/// lane. On a <paramref name="catchUp"/> step the three lanes do nothing.
	/// </summary>
	public void Tick( bool catchUp ) => Tick( catchUp, 0, 0, 0, 0 );

	// Unknown item costs still need headroom. Bound the reservation by the dynamic
	// interval so a short, healthy step can always admit work.
	static double Reserve( double intervalMs, double laneMs ) =>
		Math.Max( 0.0, Math.Min( laneMs, intervalMs * 0.1 ) );

	public void Tick( bool catchUp, double intervalMs, double gapMs, double priorWorkMs, double startMs )
	{
		var now = RealTime.Now;
		NewTick();
		// Pruning can cancel a paste and hand its roots to Take immediately.
		// Share this step's skip flag, clock and object cap with the later drain.
		var skip = BlueprintPasteBudget.Pressured( catchUp, intervalMs, gapMs, priorWorkMs, BlueprintClock.Now() - startMs );
		var reserve = Reserve( intervalMs, BlueprintPolicy.Current().RemovalMsPerTick );
		BeginRemoval( skip || BlueprintPasteBudget.Pressured( false, intervalMs, 0, 0, BlueprintClock.Now() - startMs, reserve ) );

		if ( now - lastPrune >= 1.0 )
		{
			lastPrune = now;
			BlueprintCallers.Prune();
		}

		SendDownloads( now );
		if ( !removal.Skipped && BlueprintPasteBudget.Pressured( false, intervalMs, 0, 0, BlueprintClock.Now() - startMs, reserve ) )
			removal.Skipped = true;
		DrainRemoval();
		StepCopies( skip, intervalMs, startMs );
		StepPastes( catchUp, intervalMs, gapMs, priorWorkMs, startMs );
	}

	/// <summary>
	/// Adds a copy to the Copy lane.
	/// </summary>
	public void EnqueueCopy( BlueprintCopyJob job )
	{
		if ( job is not null && !copying.Contains( job ) ) copying.Add( job );
	}

	/// <summary>
	/// Opens this step's Copy lane and gives every copy still being made one item (one slice of its
	/// roots, or one batch of its groups walk), while the lane has time, so several players' copies take
	/// turns. Copies whose player left are dropped without a refusal. A catch-up step serializes
	/// nothing. Returns how many roots were serialized.
	/// </summary>
	public int StepCopies( bool catchUp ) => StepCopies( catchUp, 0, 0 );

	int StepCopies( bool skip, double intervalMs, double startMs )
	{
		DropCopies();

		var policy = BlueprintPolicy.Current();
		var reserve = Reserve( intervalMs, policy.CopyMsPerTick );
		copy.Begin( policy.CopyMsPerTick, BlueprintPasteBudget.Pressured( skip, intervalMs, 0, 0, BlueprintClock.Now() - startMs, reserve ) );
		if ( copying.Count == 0 || copy.Skipped ) return 0;

		var slice = Math.Max( 1, policy.CopySliceRoots );
		var serialized = 0;
		// Each caller can have one active copy. Put a served job behind all
		// waiting jobs, even if the lane closes after just one slice.
		for ( var turns = copying.Count; turns > 0 && copying.Count > 0 && copy.Has(); turns-- )
		{
			var mark = copy.Mark();
			if ( BlueprintPasteBudget.Pressured( false, intervalMs, 0, 0, mark - startMs, reserve ) ) break;
			var job = copying[0];
			var before = job.Done;
			job.Step( slice );
			copying.RemoveAt( 0 );
			if ( !job.IsDone ) copying.Add( job );
			copy.Charge( mark );
			serialized += job.Done - before;
		}

		return serialized;
	}

	// Removes finished copies and drops those whose player left.
	void DropCopies()
	{
		for ( var i = copying.Count - 1; i >= 0; i-- )
		{
			var job = copying[i];
			if ( job.IsDone )
			{
				copying.RemoveAt( i );
				continue;
			}

			if ( !BlueprintOwners.Connected( job.OwnerId ) )
			{
				job.Stop();
				copying.RemoveAt( i );
			}
		}
	}

	/// <summary>
	/// Opens this step's Removal lane, removes queued roots (at most
	/// <see cref="BlueprintPolicy.RemoveObjectsPerTick"/> objects), then sweeps undo bundles in what is
	/// left of the lane, <see cref="SweepBatch"/> roots at a time, at most <see cref="SweepPerTick"/>.
	/// Returns the objects removed.
	/// </summary>
	public int StepRemoval( bool catchUp )
	{
		BeginRemoval( catchUp );
		return DrainRemoval();
	}

	void BeginRemoval( bool catchUp ) => removal.Begin( BlueprintPolicy.Current().RemovalMsPerTick, catchUp );

	int DrainRemoval()
	{
		var removed = BlueprintRemoval.Step( removal, BlueprintPolicy.Current().RemoveObjectsPerTick );

		var swept = 0;
		while ( swept < SweepPerTick && BlueprintUndoBundle.Watched() > 0 && removal.Has() )
		{
			var mark = removal.Mark();
			var checkedRoots = BlueprintUndoBundle.Sweep( Math.Min( SweepBatch, SweepPerTick - swept ) );
			removal.Charge( mark );
			if ( checkedRoots <= 0 ) break;
			swept += checkedRoots;
		}

		return removed;
	}

	/// <summary>
	/// Runs pastes for one ordinary step. Returns how many objects came onto the network.
	/// </summary>
	public int StepPastes() => StepPastes( false );

	/// <summary>
	/// Opens this step's Paste lane and runs pastes in it: turns go round by owner from where the last
	/// step stopped, each turn one item of that owner's first paste that can do one, while the lane has
	/// time and fewer than <see cref="BlueprintPolicy.ServerPasteObjectsPerTick"/> objects came in. An
	/// owner whose read didn't fit the tick's read budget goes first next step, and no other paste
	/// starts reading this step, so a big group isn't overtaken by small ones forever. Nothing runs on a
	/// <paramref name="catchUp"/> step. Returns how many objects came onto the network.
	/// </summary>
	public int StepPastes( bool catchUp ) => StepPastes( catchUp, 0, 0, 0, 0 );

	/// <summary>Use the same measured admission path for fixed updates and deterministic checks.</summary>
	public int StepPastes( bool catchUp, double intervalMs, double gapMs, double priorWorkMs, double startMs )
	{
		var policy = BlueprintPolicy.Current();
		interval = intervalMs > 0 && double.IsFinite( intervalMs ) ? intervalMs : 0;
		stepStart = startMs;
		var now = BlueprintClock.Now();
		var skipWork = BlueprintPasteBudget.Pressured( catchUp, interval, gapMs, priorWorkMs, now - startMs );
		paste.Begin( policy.PasteMsPerTick, skipWork );
		PredictedSliceMs = 0;
		SpawnedThisStep = 0;
		TurnsThisStep = 0;
		budgetStamp++;

		// A busy step still retires timed-out jobs. Expire only enqueues their cleanup.
		Drop( running, now );
		Drop( waiting, now );
		GroupByOwner();
		if ( ring.Count == 0 || paste.Skipped ) return 0;

		var server = policy.ServerPasteObjectsPerTick <= 0 ? int.MaxValue : policy.ServerPasteObjectsPerTick;
		var readBlocked = false;
		var finished = false;

		// The owner whose read waited for the budget last step goes first.
		var first = blockedOwner;
		blockedOwner = Guid.Empty;

		// Only an owner that did an item is served (the round then starts after it); one that couldn't is
		// passed over without losing its place, so a step that ends on a cap starts with it next time.
		var idle = 0;
		var skip = 0;
		while ( ring.Count > 0 && paste.Has() && idle < ring.Count )
		{
			var owner = first != Guid.Empty && ring.Contains( first ) ? first : ring.At( skip );
			first = Guid.Empty;

			var acted = byOwner.TryGetValue( owner, out var jobs ) && Turn( owner, jobs, server, ref readBlocked, ref finished );
			var gone = jobs is null || AllDone( jobs );
			if ( acted )
			{
				ring.Served( owner );
				idle = 0;
				skip = 0;
				TurnsThisStep++;
			}
			else
			{
				idle++;
				if ( !gone ) skip++;
			}

			if ( gone ) ring.Remove( owner );
		}

		if ( finished )
		{
			foreach ( var job in running )
			{
				if ( job.IsDone ) Notify( job );
			}

			RemoveAllDone( running );
			RemoveAllDone( waiting );
			ForgetBudgets();
		}

		return SpawnedThisStep;
	}

	// Plain loop, not LINQ: every turn asks this.
	static bool AllDone( List<BlueprintPasteJob> jobs )
	{
		for ( var i = 0; i < jobs.Count; i++ )
		{
			if ( !jobs[i].IsDone ) return false;
		}

		return true;
	}

	static void RemoveAllDone( List<BlueprintPasteJob> jobs )
	{
		for ( var i = jobs.Count - 1; i >= 0; i-- )
		{
			if ( jobs[i].IsDone ) jobs.RemoveAt( i );
		}
	}

	// Drops the reused budgets of finished pastes, so the dictionary doesn't grow.
	void ForgetBudgets()
	{
		List<BlueprintPasteJob> gone = null;
		foreach ( var pair in stepBudgets )
		{
			if ( !pair.Key.IsDone ) continue;

			gone ??= new List<BlueprintPasteJob>();
			gone.Add( pair.Key );
		}

		if ( gone is null ) return;

		foreach ( var job in gone ) stepBudgets.Remove( job );
	}

	double Estimate( int stage )
	{
		var age = budgetStamp - measuredAt[stage];
		if ( (age == 0 || age == 1) && sliceCost[stage] > 0 ) return sliceCost[stage];
		return Reserve( interval, paste.LimitMs );
	}

	void Measure( int stage, double ms )
	{
		if ( !(ms > 0) || !double.IsFinite( ms ) ) return;
		// Predict the whole next turn, even when the last turn brought in several roots.
		sliceCost[stage] = measuredAt[stage] == budgetStamp ? Math.Max( sliceCost[stage], ms ) : ms;
		measuredAt[stage] = budgetStamp;
	}

	// One owner's turn: the first of its pastes that can do an item does one. True when one did.
	bool Turn( Guid owner, List<BlueprintPasteJob> jobs, int server, ref bool readBlocked, ref bool finished )
	{
		foreach ( var job in jobs )
		{
			if ( job.IsDone ) continue;

			var now = BlueprintClock.Now();
			if ( job.Expired( now ) )
			{
				job.Expire();
				finished = true;
				continue;
			}

			if ( interval > 0 && now - stepStart >= BlueprintPasteBudget.WorkWindow( interval ) ) return false;

			if ( !job.IsPrepared )
			{
				if ( readBlocked ) continue;

				var queued = !running.Contains( job );
				if ( queued && (!HasSlot() || !CanRead()) ) continue;

				var before = job.ReadProgress;
				var mark = paste.Mark();
				PredictedSliceMs = Estimate( ReadStage );
				if ( BlueprintPasteBudget.Pressured( false, interval, 0, 0, mark - stepStart, PredictedSliceMs ) ) continue;
				if ( queued ) Run( job );
				var refused = job.PrepareStep( this );
				var ms = BlueprintClock.Now() - mark;
				paste.ChargeMs( ms );
				if ( job.IsPrepared || job.ReadProgress > before ) Measure( ReadStage, ms );

				if ( refused is not null )
				{
					// Expire sends its own notice even when a job never reached the running list.
					if ( refused != BlueprintPasteJob.TimeoutReason ) BlueprintOnce.Refuse( job.Owner, refused );
					finished = true;
					return true;
				}

				if ( job.IsPrepared || job.ReadProgress > before ) return true;

				// The read didn't fit this tick: nothing else starts reading, and this owner goes first next step.
				readBlocked = true;
				blockedOwner = owner;
				continue;
			}

			if ( SpawnedThisStep >= server && !job.AllIn ) continue;

			var stage = job.Warmup is not null ? WarmStage : !job.AllIn ? SpawnStage :
				job.IsReleasing ? ReleaseStage : EnableStage;
			PredictedSliceMs = Estimate( stage );
			var budget = BudgetOf( job );
			var own = budget.Objects;
			var stepMark = paste.Mark();
			if ( BlueprintPasteBudget.Pressured( false, interval, 0, 0, stepMark - stepStart, PredictedSliceMs ) ) continue;

			// A paste read by hand while in line (tests) runs like any other.
			if ( !running.Contains( job ) ) Run( job );
			budget.Objects = Math.Min( own, server - SpawnedThisStep );
			budget.AtLeastOne = SpawnedThisStep == 0;
			budget.OneItem = true;
			budget.Items = 0;
			budget.DeadlineMs = paste.LimitMs > 0 ? stepMark + Math.Max( 0.0, paste.LimitMs - paste.Spent ) : double.PositiveInfinity;
			if ( interval > 0 ) budget.DeadlineMs = Math.Min( budget.DeadlineMs, stepStart + BlueprintPasteBudget.WorkWindow( interval ) );

			var spentBefore = budget.Spent;
			var done = job.Step( budget );
			if ( job.Refusal == BlueprintPasteJob.FailedReason && job.Owner is not null )
				BlueprintOnce.Refuse( job.Owner, job.Refusal );
			var cost = BlueprintClock.Now() - stepMark;
			paste.ChargeMs( cost );
			if ( budget.Items > 0 && !job.IsCancelled ) Measure( stage, cost );

			var spent = budget.Spent - spentBefore;
			budget.Objects = own == int.MaxValue ? int.MaxValue : own - spent;
			SpawnedThisStep += spent;
			if ( done ) finished = true;
			if ( budget.Items > 0 || done ) return true;
		}

		return false;
	}

	// This step's allowance of one paste, shared by all its turns this step. The budget objects are
	// reused across steps (nothing is allocated per step); this resets one for the step's first turn.
	BlueprintPasteBudget BudgetOf( BlueprintPasteJob job )
	{
		var stamp = budgetStamp;
		if ( stepBudgets.TryGetValue( job, out var budget ) && budget.Stamp == stamp ) return budget;

		if ( budget is null )
		{
			budget = new BlueprintPasteBudget { Stamp = stamp };
			stepBudgets[job] = budget;
		}
		else budget.Stamp = stamp;

		var policy = BlueprintPolicy.Current();
		budget.Roots = Math.Max( 1, policy.PastePerTick );
		budget.Objects = policy.PasteObjectsPerTick <= 0 ? int.MaxValue : policy.PasteObjectsPerTick;
		budget.Release = policy.ReleaseRootsPerTick;
		budget.Rooted = 0;
		budget.Released = 0;
		budget.Spent = 0;
		budget.Items = 0;
		budget.OneItem = false;
		budget.AtLeastOne = false;
		budget.DeadlineMs = double.PositiveInfinity;
		return budget;
	}

	// Each owner's pastes, running first and then queued, oldest first; owners with any join the ring.
	void GroupByOwner()
	{
		foreach ( var list in byOwner.Values )
		{
			list.Clear();
			spareLists.Add( list );
		}

		byOwner.Clear();
		Add( running );
		Add( waiting );

		// Owners with nothing left leave the ring.
		if ( ring.Count > byOwner.Count )
		{
			for ( var i = ring.Count - 1; i >= 0; i-- )
			{
				var owner = ring.At( i );
				if ( !byOwner.ContainsKey( owner ) ) ring.Remove( owner );
			}
		}
	}

	void Add( List<BlueprintPasteJob> jobs )
	{
		foreach ( var job in jobs )
		{
			if ( job.IsDone ) continue;

			if ( !byOwner.TryGetValue( job.OwnerId, out var list ) )
			{
				if ( spareLists.Count > 0 )
				{
					list = spareLists[spareLists.Count - 1];
					spareLists.RemoveAt( spareLists.Count - 1 );
				}
				else list = new List<BlueprintPasteJob>();

				byOwner[job.OwnerId] = list;
			}

			list.Add( job );
			ring.Add( job.OwnerId );
		}
	}

	// Removes finished pastes and cancels those whose player left.
	void Drop( List<BlueprintPasteJob> jobs, double now )
	{
		for ( var i = jobs.Count - 1; i >= 0; i-- )
		{
			var job = jobs[i];
			if ( !job.IsDone && job.Expired( now ) ) job.Expire();
			if ( !job.IsDone && BlueprintOwners.Connected( job.OwnerId ) ) continue;

			if ( !job.IsDone ) job.Cancel();
			stepBudgets.Remove( job );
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
