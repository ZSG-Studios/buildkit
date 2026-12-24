//
// Host only: this file runs on the host and is never sent to clients.
// Every Stack rule and action is decided here. Startup code below plugs it into StackHost.
//

StackHost.Hooks().Host = new StackHostAdapter();

/// <summary>
/// One stateless object that answers for the host side; it survives a hotload with the hooks that hold it.
/// </summary>
public sealed class StackHostAdapter : StackHostApi
{
	/// <summary>
	/// Forward the complete request for host admission.
	/// </summary>
	public override StackRefusal Start( StackStart start ) => StackServerHost.Start( start.Caller, start.Target, start.Request, start.Events );

	/// <summary>
	/// Read the current policy on every update.
	/// </summary>
	public override int MaxPerStack()
	{
		StackExtenderLoader.Apply( StackServerHost.Policy() );
		return StackRequest.PlayerLimit( StackServerHost.Policy().MaxPerStack );
	}

	/// <summary>
	/// Return whether the host handled the undo bundle.
	/// </summary>
	public override bool Removed( StackUndoBundle bundle ) => StackServerHost.Removed( bundle );
}

/// <summary>
/// Forwards one job's copy reports through named methods across script reloads.
/// </summary>
public sealed class StackJobForwarder
{
	readonly StackServerState state;
	readonly StackPlayerState player;
	readonly Connection caller;
	readonly StackJobEvents events;

	public StackJobForwarder( StackServerState state, StackPlayerState player, Connection caller, StackJobEvents events )
	{
		this.state = state;
		this.player = player;
		this.caller = caller;
		this.events = events;
	}

	/// <summary>
	/// Keep the tool's lifetime and completion delegates as supplied at admission.
	/// </summary>
	public StackJobEvents Bind() => new StackJobEvents
	{
		Alive = events?.Alive,
		Spawned = Spawned,
		Placed = Placed,
		Finished = events?.Finished
	};

	void Spawned( GameObject copy, int remaining )
	{
		state.AddCopy( player, copy );
		events?.Spawned?.Invoke( copy, remaining );
	}

	void Placed( List<GameObject> copies )
	{
		// Count this step before reporting it so later spawns see the updated limits.
		StackSandboxLimits.Count( caller, copies );
		events?.Placed?.Invoke( copies );
	}
}

/// <summary>
/// The host side of Stack: checks a stack against the rules and the policy, then queues it.
/// </summary>
public static class StackServerHost
{
	static readonly StackServerState state = new();

	/// <summary>
	/// Stack's limits. Change the values to set the rules for this server.
	/// </summary>
	public static StackPolicy Policy() => state.Policy;

	/// <summary>
	/// The host's Stack state (queue and per-player state).
	/// </summary>
	public static StackServerState State() => state;

	/// <summary>
	/// Checks a stack for <paramref name="caller"/> on <paramref name="target"/> without starting it:
	/// null when it may go ahead, or why not.
	/// </summary>
	public static StackRefusal Check( Connection caller, GameObject target, StackRequest request, float now )
		=> CheckPlacement( caller, target, request, now, out _, out _ );

	// Queue exactly the transforms that passed the world check.
	static StackRefusal CheckPlacement( Connection caller, GameObject target, StackRequest request, float now,
		out GameObject source, out List<Transform> placements )
	{
		source = null;
		placements = null;
		StackExtenderLoader.Apply( state.Policy );
		if ( caller is null || request is null ) return StackRefusal.Of( "stack.refuse.unavailable" );
		if ( !StackRequest.Permitted( request.Weld, request.NoCollide ) ) return StackRefusal.Of( "stack.refuse.unavailable" );
		if ( !target.IsValid() ) return StackRefusal.Of( "stack.refuse.no_target" );

		source = StackSource.Find( target );
		if ( source is null ) return StackRefusal.Of( "stack.refuse.not_prop" );
		if ( StackTool.Leaving( source ) || StackRemoval.IsPending( source ) ) return StackRefusal.Of( "stack.refuse.no_target" );
		if ( !OwnableExtensions.HasAccess( source, caller ) ) return StackRefusal.Of( "stack.refuse.not_yours" );

		var policy = state.Policy;
		if ( policy.MaxPerStack > 0 && request.Count > policy.MaxPerStack )
			return StackRefusal.Limit( "stack.refuse.limit", policy.MaxPerStack );

		var player = state.For( caller );
		ReleaseStale( player, target.Scene );
		if ( player.IsBusy() ) return StackRefusal.Of( "stack.refuse.busy" );

		// The cheap per-player rate first: the totals below may walk every recorded copy.
		if ( !StackRate.Allows( player.Starts, now, policy.MaxStacksPerMinute ) )
			return StackRefusal.Limit( "stack.refuse.rate", policy.MaxStacksPerMinute );

		if ( policy.MaxTotalProps > 0 && player.Alive() + request.Count > policy.MaxTotalProps )
			return StackRefusal.Limit( "stack.refuse.total", policy.MaxTotalProps );

		if ( !FitsServerTotal( request.Count, now ) )
			return StackRefusal.Limit( "stack.refuse.server_total", policy.MaxTotalPropsServer );

		var sandbox = StackSandboxLimits.Check( caller, source, request );
		if ( sandbox is not null ) return sandbox;

		placements = Placements( source, request );
		foreach ( var placement in placements )
			if ( !StackPlacement.InWorld( placement ) ) return StackRefusal.Of( "stack.refuse.out_of_world" );

		if ( !StackJob.Allowed( caller, target, source, source, request ) )
			return StackRefusal.Of( "stack.refuse.not_yours" );
		return null;
	}

	/// <summary>
	/// Stops <paramref name="player"/>'s running stack when nothing will ever step it again: its original
	/// is gone or lives in another scene than <paramref name="scene"/> (the map changed while it ran and
	/// took the queue runner with it). Without this the player would stay busy. Returns whether it did.
	/// </summary>
	public static bool ReleaseStale( StackPlayerState player, Scene scene )
	{
		if ( player?.Active is not { Done: false } active ) return false;
		if ( active.Source.IsValid() && active.Source.Scene == scene ) return false;

		active.Stop();
		return true;
	}

	/// <summary>
	/// Whether <paramref name="adding"/> more copies fit the policy's server-wide total, counting every
	/// player's stacked copies (also of players who left) and the copies queued stacks have still to
	/// place. Cheap while far below the limit: it walks the copies only when the running count
	/// (<see cref="StackServerState.Tracked"/>, never too low) says the limit may be reached.
	/// </summary>
	public static bool FitsServerTotal( int adding ) => FitsServerTotal( adding, float.NaN );

	/// <summary>
	/// <see cref="FitsServerTotal(int)"/> at time <paramref name="now"/>: near the limit it walks the
	/// copies at most once per <paramref name="now"/> (<see cref="StackServerState.AliveTotalAt"/>), so
	/// many requests in one tick cost one walk. NaN walks every time.
	/// </summary>
	public static bool FitsServerTotal( int adding, float now )
	{
		var max = state.Policy.MaxTotalPropsServer;
		if ( max <= 0 ) return true;

		var pending = 0;
		foreach ( var job in state.Queue )
			pending += job.Remaining();

		if ( state.Tracked + pending + adding <= max ) return true;
		var alive = float.IsNaN( now ) ? state.AliveTotal() : state.AliveTotalAt( now );
		return alive + pending + adding <= max;
	}

	/// <summary>
	/// Where the copies of <paramref name="source"/> go for <paramref name="request"/>.
	/// </summary>
	public static List<Transform> Placements( GameObject source, StackRequest request )
		=> StackPlacement.PlaceAll( request.Layout, source.WorldTransform, StackSource.Bounds( source ), request.Count );

	/// <summary>
	/// Checks and queues a stack. Returns null when queued, or why it was refused. The job is placed
	/// over the next fixed updates (see <see cref="Tick"/>); call <see cref="StackJob.Step"/> to drive it directly.
	/// </summary>
	public static StackRefusal Start( Connection caller, GameObject target, StackRequest request, StackJobEvents events )
	{
		// First, so a stack left over from before a map change is stepped (or released) in this scene.
		if ( target.IsValid() ) StackQueueRunner.Ensure( target.Scene );

		var job = Begin( caller, target, request, events, out var refusal );
		return job is null ? refusal : null;
	}

	/// <summary>
	/// Checks a stack and, when allowed, creates its job, records it against the player and adds it to the
	/// queue, without creating the runner. Returns the job, or null with <paramref name="refusal"/> set.
	/// Every call counts toward the caller's <see cref="StackPolicy.MaxRequestsPerSecond"/>, checked
	/// before anything else, so a flood of requests (refused or not) costs a list check each.
	/// </summary>
	public static StackJob Begin( Connection caller, GameObject target, StackRequest request, StackJobEvents events, out StackRefusal refusal )
	{
		var now = Time.Now;
		if ( caller is null )
		{
			refusal = StackRefusal.Of( "stack.refuse.unavailable" );
			return null;
		}

		var perSecond = state.Policy.MaxRequestsPerSecond;
		if ( !StackRate.TryRequest( state.For( caller ).Requests, now, perSecond ) )
		{
			refusal = StackRefusal.Limit( "stack.refuse.requests", perSecond );
			return null;
		}

		PruneDeparted();

		refusal = CheckPlacement( caller, target, request, now, out var source, out var placements );
		if ( refusal is not null ) return null;

		var player = state.For( caller );
		var forwarder = new StackJobForwarder( state, player, caller, events );
		var job = new StackJob( caller, source, request, placements, forwarder.Bind() ) { OriginalHit = target };

		StackRate.Record( player.Starts, now );
		player.Active = job;
		state.Queue.Add( job );
		return job;
	}

	/// <summary>
	/// How often, in seconds, <see cref="Tick"/> forgets players who left (at most).
	/// </summary>
	public const float PruneEvery = 1f;

	/// <summary>
	/// <see cref="Tick(float, bool)"/> at the current time, not a catch-up step.
	/// </summary>
	public static void Tick() => Tick( Time.Now, false );

	/// <summary>
	/// <see cref="Tick(float, bool)"/>, not a catch-up step. Tests pass <paramref name="now"/>.
	/// </summary>
	public static void Tick( float now ) => Tick( now, false );

	/// <summary>
	/// One fixed step of Stack's host work, in two time lanes that skip catch-up steps
	/// (<paramref name="catchUp"/>, from <see cref="StackTickMeter.BeginTick"/>):
	/// <list type="bullet">
	/// <item>Removal (<see cref="StackPolicy.RemovalMsPerTick"/>): undone stacks' copies, newest first,
	/// at most <see cref="StackPolicy.RemoveObjectsPerTick"/> objects; then, with what is left of the
	/// window, up to <see cref="StackUndoBundle.SweepPerTick"/> bundled copies are checked so a bundle
	/// with nothing left leaves the undo history.</item>
	/// <item>Copies (<see cref="StackPolicy.CopyMsPerTick"/>): owners take turns from the one after the
	/// last served (<see cref="StackServerState.Owners"/>); each places its oldest running stack's next
	/// copies, up to <see cref="StackPolicy.SpawnsPerTick"/>, while the lane has time and the step is
	/// under <see cref="StackPolicy.SpawnsPerTickTotal"/>. So an owner with three stacks gets no more
	/// turns than one with one, and every owner is served within one round.</item>
	/// </list>
	/// Stacks of players who left are stopped first (at most every <see cref="PruneEvery"/> seconds of
	/// <paramref name="now"/>). A stack that throws is stopped (keeping what it placed), so one bad stack
	/// can't stall the others. Allocates nothing per tick.
	/// </summary>
	public static void Tick( float now, bool catchUp ) => Tick( now, catchUp, null );

	/// <summary>Recheck fixed-step headroom after removal and before each owner's copy turn.</summary>
	public static void Tick( float now, bool catchUp, StackFixedPressure pressure )
		=> Tick( now, catchUp, pressure, null );

	public static void Tick( float now, bool catchUp, StackFixedPressure pressure, StackRunnerSlice sample )
	{
		if ( sample is not null ) sample.HostEntry = StackClock.Now();
		var policy = state.Policy;

		var removal = OpenRemoval( catchUp );
		if ( sample is not null ) sample.AfterOpen = StackClock.Now();
		StackRemoval.Step( removal, policy.RemoveObjectsPerTick );
		if ( sample is not null ) sample.AfterRemoval = StackClock.Now();
		Sweep( removal );
		if ( sample is not null ) sample.AfterSweep = StackClock.Now();

		state.Copies.Begin( policy.CopyMsPerTick, catchUp || pressure?.Busy() == true );
		if ( sample is not null )
		{
			sample.AfterCopyWindow = StackClock.Now();
			sample.CopySkipped = state.Copies.Skipped;
		}
		state.SyncJobs();
		if ( sample is not null ) sample.AfterSync = StackClock.Now();
		if ( state.Queue.Count == 0 ) return;

		if ( sample is not null ) sample.Queued = true;
		if ( now - state.LastPrune >= PruneEvery || now < state.LastPrune )
		{
			state.LastPrune = now;
			PruneDeparted();
			if ( sample is not null ) sample.Pruned = true;
		}

		if ( sample is not null ) sample.AfterPrune = StackClock.Now();
		PlaceCopies( policy, pressure, sample );
		if ( sample is not null ) sample.AfterDispatch = StackClock.Now();
		state.DropDone();
		if ( sample is not null ) sample.AfterDrop = StackClock.Now();
	}

	/// <summary>
	/// Opens this step's removal window (<see cref="StackPolicy.RemovalMsPerTick"/>, skipped on a catch-up
	/// step). <see cref="Tick(float, bool)"/> calls it; tests call it to start a window, and
	/// <see cref="Removed"/> before the first step of the scene.
	/// </summary>
	public static StackTickBudget OpenRemoval( bool catchUp )
	{
		state.Removal.Begin( state.Policy.RemovalMsPerTick, catchUp );
		return state.Removal;
	}

	/// <summary>
	/// Batches of bundled copies checked per <see cref="StackTickBudget.Has"/> in the removal lane's sweep.
	/// </summary>
	public const int SweepBatch = 16;

	// Big stacks' undo bundles whose copies are all gone remove themselves: a budget of copies per
	// step, in batches of 16 timed into what is left of the removal window.
	static void Sweep( StackTickBudget removal )
	{
		var swept = 0;
		while ( swept < StackUndoBundle.SweepPerTick && StackUndoBundle.Watched() > 0 && removal.Has() )
		{
			var mark = removal.Mark();
			var checkedNow = StackUndoBundle.Sweep( Math.Min( SweepBatch, StackUndoBundle.SweepPerTick - swept ) );
			removal.Charge( mark );
			if ( checkedNow <= 0 ) break;
			swept += checkedNow;
		}
	}

	static void PlaceCopies( StackPolicy policy, StackFixedPressure pressure, StackRunnerSlice runnerSample )
	{
		var copies = state.Copies;
		var owners = state.Owners;
		var perOwner = Math.Max( 1, policy.SpawnsPerTick );
		var left = policy.SpawnsPerTickTotal > 0 ? policy.SpawnsPerTickTotal : int.MaxValue;

		for ( var turns = owners.Count; turns > 0 && owners.Count > 0 && left > 0 && copies.Has(); turns-- )
		{
			if ( pressure?.Busy() == true )
			{
				if ( runnerSample is not null ) runnerSample.TurnBusy = true;
				break;
			}
			var owner = owners.At( 0 );
			var job = state.OldestRunning( owner );
			if ( job is null )
			{
				state.DropOwner( owner );
				continue;
			}

			var before = job.Copies().Count;
			var profile = job.Profile;
			StackJobSlice sample = null;
			var start = 0.0;
			if ( profile is not null )
			{
				var meter = StackTickMeter.State();
				if ( meter.InTick && StackClock.State().Override is null && job.Owner is not null && job.Owner == Connection.Local &&
					Networking.IsHost && Connection.All.Count() == 1 && profile.Current is null &&
					profile.Used >= 0 && profile.Used < profile.Slices.Count && profile.Used < StackRequest.MaxCount )
					sample = profile.Slices[profile.Used];

				if ( sample is null || sample.Tick != 0 )
				{
					sample = null;
					job.Profile = null;
				}
				else
				{
					profile.Used++;
					profile.Current = sample;
					sample.Tick = meter.Ticks + 1;
					start = StackClock.Now();
				}
			}
			try
			{
				job.Step( Math.Min( perOwner, left ), copies );
			}
			catch ( Exception e )
			{
				Log.Warning( $"Stack: a stack failed and was stopped: {e.Message}" );
				job.Stop();
			}
			finally
			{
				if ( sample is not null )
				{
					sample.TurnMs = StackClock.Now() - start;
					sample.Copies = job.Copies().Count - before;
					profile.Current = null;
					if ( job.Done || profile.Used >= profile.Slices.Count ) job.Profile = null;
				}
			}

			left -= Math.Max( 0, job.Copies().Count - before );
			owners.Served( owner );
			if ( !state.HasRunning( owner ) ) state.DropOwner( owner );
		}
	}

	/// <summary>
	/// Removes the copies of a big stack whose undo bundle an undo removed (the <see cref="StackHostHooks.Removed"/>
	/// hook). Up to <see cref="StackPolicy.ImmediateRoots"/> copies go at once. More are handed to the
	/// removal queue (<see cref="StackRemoval.Take"/> with this step's removal window): each is NotSaved
	/// and frozen at once, a burst goes now inside the window, and the rest go over the next steps,
	/// newest first, so what is left of a chain stays welded. The queue holds the step's object cap
	/// (<see cref="StackPolicy.RemoveObjectsPerTick"/>) per window itself, so several undos in one step
	/// together stay within it, and a burst between steps carries its time into the lane's next window.
	/// The owner gets a "Removing" notice when 32 or more were taken. Returns true (it always handles
	/// the bundle).
	/// </summary>
	public static bool Removed( StackUndoBundle bundle )
	{
		if ( bundle is null ) return false;

		var policy = state.Policy;
		var members = bundle.Members;
		var threshold = Math.Max( 0, policy.ImmediateRoots );
		var live = 0;
		foreach ( var member in members )
		{
			if ( !member.IsValid() || member.IsDestroyed ) continue;
			if ( ++live > threshold ) break;
		}

		if ( live <= threshold )
		{
			bundle.RemoveMembers();
			return true;
		}

		// Before the first step there is no window yet: open one, so the burst has a limit.
		var removal = state.Removal;
		if ( removal.Windows == 0 ) OpenRemoval( false );
		if ( bundle.IsValid() ) StackQueueRunner.Ensure( bundle.Scene );

		// Hand everything over; the queue itself bursts inside the current window and keeps the step's
		// object cap across every Take and Step of that window.
		var taken = StackRemoval.Take( members, bundle.OwnerId, removal, policy.RemoveObjectsPerTick );
		bundle.ClearMembers();

		if ( taken >= NoticeAt )
		{
			var owner = Connection.Find( bundle.OwnerId );
			if ( owner is not null )
			{
				Sandbox.UI.Notices.SendLocalizedNotice( owner, "delete_sweep", StackLook.Accent, "#stack.notice.removing",
					new Dictionary<string, string> { { "count", taken.ToString() } }, 3 );
			}
		}

		return true;
	}

	/// <summary>
	/// How many copies handed to the removal queue at once earn the owner a "Removing" notice.
	/// </summary>
	public const int NoticeAt = 32;

	/// <summary>
	/// Forgets the state of every player who is no longer connected and stops their running stack.
	/// Returns how many were forgotten.
	/// </summary>
	public static int PruneDeparted()
	{
		var connected = state.ConnectedBuffer();
		connected.Clear();
		StackOwners.AddConnectedIds( connected );
		return state.Prune( connected );
	}

	/// <summary>
	/// Stops every queued stack (keeping what was placed), forgets all player state, owner turns and the
	/// lanes' windows, and removes the queue runner from <paramref name="scene"/>. Copies already handed
	/// to the removal queue are removed at once. The policy is kept.
	/// </summary>
	public static void Clear( Scene scene )
	{
		foreach ( var job in state.Queue.ToList() )
			job?.Stop();

		state.ForgetJobs();
		state.ForgetPlayers();
		StackRemoval.Flush();
		StackQueueRunner.Remove( scene );
	}
}
