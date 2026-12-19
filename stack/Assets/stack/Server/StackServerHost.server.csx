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
		if ( player.IsBusy() ) return StackRefusal.Of( "stack.refuse.busy" );

		if ( policy.MaxTotalProps > 0 && player.Alive() + request.Count > policy.MaxTotalProps )
			return StackRefusal.Limit( "stack.refuse.total", policy.MaxTotalProps );

		var sandbox = StackSandboxLimits.Check( caller, source, request );
		if ( sandbox is not null ) return sandbox;

		if ( !StackRate.Allows( player.Starts, now, policy.MaxStacksPerMinute ) )
			return StackRefusal.Limit( "stack.refuse.rate", policy.MaxStacksPerMinute );

		foreach ( var placement in Placements( source, request ) )
			if ( !StackPlacement.InWorld( placement ) ) return StackRefusal.Of( "stack.refuse.out_of_world" );

		return null;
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
		var job = Begin( caller, target, request, events, out var refusal );
		if ( job is null ) return refusal;

		StackQueueRunner.Ensure( target.Scene );
		return null;
	}

	/// <summary>
	/// Checks a stack and, when allowed, creates its job, records it against the player and adds it to the
	/// queue, without creating the runner. Returns the job, or null with <paramref name="refusal"/> set.
	/// </summary>
	public static StackJob Begin( Connection caller, GameObject target, StackRequest request, StackJobEvents events, out StackRefusal refusal )
	{
		PruneDeparted();

		var now = Time.Now;
		refusal = Check( caller, target, request, now );
		if ( refusal is not null ) return null;

		var source = StackSource.Find( target );
		var player = state.For( caller );
		var job = new StackJob( caller, source, request, Placements( source, request ), new StackJobEvents
		{
			Alive = events?.Alive,
			Spawned = ( GameObject copy, int remaining ) =>
			{
				player.Copies.Add( copy );
				events?.Spawned?.Invoke( copy, remaining );
			},
			Finished = ( List<GameObject> placed ) =>
			{
				// The tool counts the copies toward Sandbox's limits with its post tool action, but only
				// while it and its player are there (Alive). Otherwise count them here, for the owner.
				var toolGone = events?.Alive is not null && !events.Alive();
				if ( toolGone ) StackSandboxLimits.Count( caller, placed );
				events?.Finished?.Invoke( placed );
			}
		} );

		StackRate.Record( player.Starts, now );
		player.Active = job;
		state.Queue.Add( job );
		return job;
	}

	/// <summary>
	/// Steps every queued stack by the policy's spawns per tick and drops finished ones. Stacks of
	/// players who left are stopped first. A stack that throws is stopped (keeping what it placed), so
	/// one bad stack can't stall the others.
	/// </summary>
	public static void Tick()
	{
		if ( state.Queue.Count == 0 ) return;

		PruneDeparted();

		var perTick = Math.Max( 1, state.Policy.SpawnsPerTick );
		foreach ( var job in state.Queue.ToList() )
		{
			try
			{
				job.Step( perTick );
			}
			catch ( Exception e )
			{
				Log.Warning( $"Stack: a stack failed and was stopped: {e.Message}" );
				job.Stop();
			}
		}

		state.Queue.RemoveAll( job => job.Done );
	}

	/// <summary>
	/// Forgets the state of every player who is no longer connected and stops their running stack.
	/// Returns how many were forgotten.
	/// </summary>
	public static int PruneDeparted()
		=> state.Prune( Connection.All.Select( c => c.Id ).ToHashSet() );

	/// <summary>
	/// Stops every queued stack (keeping what was placed), forgets all player state and removes the
	/// queue runner from <paramref name="scene"/>. The policy is kept.
	/// </summary>
	public static void Clear( Scene scene )
	{
		foreach ( var job in state.Queue.ToList() )
			job.Stop();

		state.Queue.Clear();
		state.Players.Clear();
		StackQueueRunner.Remove( scene );
	}
}
