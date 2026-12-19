//
// Host only: this file runs on the host and is never sent to clients.
// Every Stack rule and action is decided here. Startup code below plugs it into StackHost.
//

StackHost.Hooks().Start = ( StackStart start ) => StackServerHost.Start( start.Caller, start.Target, start.Request, start.Events );
StackHost.Hooks().MaxPerStack = () => StackServerHost.Policy().MaxPerStack;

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
	{
		if ( caller is null || request is null ) return StackRefusal.Of( "stack.refuse.unavailable" );
		if ( !target.IsValid() ) return StackRefusal.Of( "stack.refuse.no_target" );

		var source = StackSource.Find( target );
		if ( source is null ) return StackRefusal.Of( "stack.refuse.not_prop" );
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

		foreach ( var placement in Placements( source, request ) )
			if ( !StackPlacement.InWorld( placement ) ) return StackRefusal.Of( "stack.refuse.out_of_world" );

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

		refusal = Check( caller, target, request, now );
		if ( refusal is not null ) return null;

		var source = StackSource.Find( target );
		var player = state.For( caller );
		var job = new StackJob( caller, source, request, Placements( source, request ), new StackJobEvents
		{
			Alive = events?.Alive,
			Spawned = ( GameObject copy, int remaining ) =>
			{
				state.AddCopy( player, copy );
				events?.Spawned?.Invoke( copy, remaining );
			},
			// Each step's copies count toward Sandbox's limits at once, so other spawns can't use
			// their room while the stack runs (Sandbox skips them when the post tool action fires).
			Placed = ( List<GameObject> copies ) =>
			{
				StackSandboxLimits.Count( caller, copies );
				events?.Placed?.Invoke( copies );
			},
			Finished = events?.Finished
		} );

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
	/// <see cref="Tick(float)"/> at the current time. The queue runner calls it every fixed update.
	/// </summary>
	public static void Tick() => Tick( Time.Now );

	/// <summary>
	/// Steps the queued stacks and drops finished ones. Each stack places up to the policy's
	/// <see cref="StackPolicy.SpawnsPerTick"/>, and all of them together up to
	/// <see cref="StackPolicy.SpawnsPerTickTotal"/>: the budget is handed out round-robin, starting with
	/// the stack after the last one served, so with more stacks than budget every stack still gets its
	/// turn. Stacks of players who left are stopped first (at most every <see cref="PruneEvery"/>
	/// seconds of <paramref name="now"/>). A stack that throws is stopped (keeping what it placed), so
	/// one bad stack can't stall the others. Also checks up to <see cref="StackUndoBundle.SweepPerTick"/>
	/// copies of big stacks' undo bundles, so a bundle with nothing left leaves the undo history.
	/// Allocates nothing per tick.
	/// </summary>
	public static void Tick( float now )
	{
		// Big stacks' undo bundles whose copies are all gone remove themselves, a budget per tick.
		StackUndoBundle.Sweep( StackUndoBundle.SweepPerTick );

		if ( state.Queue.Count == 0 ) return;

		if ( now - state.LastPrune >= PruneEvery || now < state.LastPrune )
		{
			state.LastPrune = now;
			PruneDeparted();
		}

		var jobs = state.QueueSnapshot();
		var count = jobs.Count;
		var perJob = Math.Max( 1, state.Policy.SpawnsPerTick );
		var budget = state.Policy.SpawnsPerTickTotal > 0 ? state.Policy.SpawnsPerTickTotal : int.MaxValue;
		var start = state.Cursor >= 0 && state.Cursor < count ? state.Cursor : 0;
		var next = ( start + 1 ) % count;

		for ( int i = 0; i < count && budget > 0; i++ )
		{
			var index = ( start + i ) % count;
			var job = jobs[index];
			next = ( index + 1 ) % count;
			if ( job.Done ) continue;

			var before = job.Copies().Count;
			try
			{
				job.Step( Math.Min( perJob, budget ) );
			}
			catch ( Exception e )
			{
				Log.Warning( $"Stack: a stack failed and was stopped: {e.Message}" );
				job.Stop();
			}

			budget -= Math.Max( 0, job.Copies().Count - before );
		}

		state.Queue.RemoveAll( job => job.Done );
		state.Cursor = NextCursor( jobs, next );
	}

	/// <summary>
	/// Where the next tick starts: the queue index of the first stack still running, going round from
	/// <paramref name="from"/> in this tick's snapshot.
	/// </summary>
	static int NextCursor( List<StackJob> jobs, int from )
	{
		for ( int k = 0; k < jobs.Count; k++ )
		{
			var job = jobs[( from + k ) % jobs.Count];
			if ( job.Done ) continue;

			var index = state.Queue.IndexOf( job );
			if ( index >= 0 ) return index;
		}

		return 0;
	}

	/// <summary>
	/// Forgets the state of every player who is no longer connected and stops their running stack.
	/// Returns how many were forgotten.
	/// </summary>
	public static int PruneDeparted()
		=> state.Prune( state.Connected( Connection.All ) );

	/// <summary>
	/// Stops every queued stack (keeping what was placed), forgets all player state and removes the
	/// queue runner from <paramref name="scene"/>. The policy is kept.
	/// </summary>
	public static void Clear( Scene scene )
	{
		foreach ( var job in state.Queue.ToList() )
			job.Stop();

		state.Queue.Clear();
		state.ForgetPlayers();
		StackQueueRunner.Remove( scene );
	}
}
