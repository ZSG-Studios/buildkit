/// <summary>One owner turn in the opt-in solo editor profile. Durations are milliseconds.</summary>
public sealed class StackJobSlice
{
	public long Tick { get; set; }
	public int Copies { get; set; }
	public double TurnMs { get; set; }
	public double ContinueMs { get; set; }
	public double RoomMs { get; set; }
	public double SpawnMs { get; set; }
	public double WeldMs { get; set; }
	public double CallbacksMs { get; set; }
	public double FinishMs { get; set; }
}

/// <summary>Clock boundaries for one fixed tick, including ticks with no owner turn.</summary>
public sealed class StackRunnerSlice
{
	public long Tick { get; set; }
	public bool CatchUp { get; set; }
	public bool EntryBusy { get; set; }
	public bool CopySkipped { get; set; }
	public bool TurnBusy { get; set; }
	public bool Pruned { get; set; }
	public bool Queued { get; set; }
	public double Start { get; set; }
	public double AfterPressure { get; set; }
	public double BeforeHost { get; set; }
	public double HostEntry { get; set; }
	public double AfterOpen { get; set; }
	public double AfterRemoval { get; set; }
	public double AfterSweep { get; set; }
	public double AfterCopyWindow { get; set; }
	public double AfterSync { get; set; }
	public double AfterPrune { get; set; }
	public double AfterDispatch { get; set; }
	public double AfterDrop { get; set; }
}

/// <summary>Allocated by the probe before the first turn. No global profile or retained scene references.</summary>
public sealed class StackJobProfile
{
	public readonly List<StackRunnerSlice> RunnerTicks = new();
	public int Recorded { get; set; }
	public readonly List<StackJobSlice> Slices = new();
	public int Used { get; set; }
	public StackJobSlice Current { get; set; }
}

/// <summary>
/// One queued stack on the host: the placements worked out when it started, and the copies placed so
/// far. <see cref="Step"/> places the next few; the queue calls it every fixed update.
/// </summary>
public sealed class StackJob
{
	/// <summary>
	/// How many older copies each step checks are still there, besides the newest (a rolling window,
	/// so a step costs the same however long the stack is).
	/// </summary>
	public const int CopiesCheckedPerStep = 8;

	readonly List<Transform> placements;
	readonly List<GameObject> copies = new();
	readonly List<GameObject> stepCopies = new();
	int ticks;
	int checkCursor;

	/// <summary>
	/// The player the copies belong to.
	/// </summary>
	public Connection Owner { get; set; }

	/// <summary>
	/// Whose turn this job takes in the queue: the owner's connection id (set from <see cref="Owner"/>).
	/// Tests set it directly to stand in for many players.
	/// </summary>
	public Guid OwnerId { get; set; }

	/// <summary>
	/// The prop being copied.
	/// </summary>
	public GameObject Source { get; set; }

	// Keep the actual hit too. A child may be removed or attached to a different prop while queued.
	public GameObject OriginalHit { get; set; }

	/// <summary>
	/// What was asked for (already clamped).
	/// </summary>
	public StackRequest Request { get; set; }

	/// <summary>
	/// The tool's callbacks.
	/// </summary>
	public StackJobEvents Events { get; set; }

	public StackJobProfile Profile { get; set; }

	/// <summary>
	/// Whether the job is over, finished or stopped.
	/// </summary>
	public bool Done { get; set; }

	/// <summary>
	/// The copies placed so far.
	/// </summary>
	public IReadOnlyList<GameObject> Copies() => copies;

	/// <summary>
	/// How many copies are still to come.
	/// </summary>
	public int Remaining() => Done ? 0 : placements.Count - copies.Count;

	public StackJob( Connection owner, GameObject source, StackRequest request, List<Transform> placements, StackJobEvents events )
	{
		Owner = owner;
		OwnerId = owner is null ? Guid.Empty : owner.Id;
		Source = source;
		OriginalHit = source;
		Request = request;
		Events = events ?? new StackJobEvents();
		this.placements = placements;
	}

	/// <summary>
	/// Places up to <paramref name="count"/> more copies. Stops early, and finishes the job, when the
	/// original is gone, waiting to be removed or no longer a usable prop, the owner lost access to it,
	/// a placed copy was removed (undone), or the tool says to stop. Places only as many as still fit the
	/// owner's Sandbox limits (<see cref="StackSandboxLimits.Room"/>), and stops with the limit's refusal
	/// line once that is fewer than asked. The step's copies are reported together in one
	/// <see cref="StackJobEvents.Placed"/> call. A count of 0 or less does nothing: the job waits.
	/// Returns true once the job is done.
	/// </summary>
	public bool Step( int count ) => Step( count, null );

	/// <summary>
	/// <see cref="Step(int)"/> inside a time lane: each copy is timed into <paramref name="budget"/>
	/// (the step's checks and report go with its first and last copy), and after each copy the step
	/// goes on only while the lane has time left. The caller checks <see cref="StackTickBudget.Has"/>
	/// before calling, so the first copy always goes. Null: no lane.
	/// </summary>
	public bool Step( int count, StackTickBudget budget )
	{
		if ( Done ) return true;
		if ( count <= 0 ) return false;

		var mark = budget is null ? 0.0 : budget.Mark();
		try
		{
			ticks++;
			var sample = Profile?.Current;
			var start = sample is null ? 0.0 : StackClock.Now();
			var allowed = CanContinue();
			if ( sample is not null ) sample.ContinueMs = StackClock.Now() - start;
			if ( !allowed )
			{
				Finish();
				return true;
			}

			// Sandbox's limits were checked for the whole stack when it started, but the owner may have
			// spawned other things since: place only what still fits, and stop when nothing does.
			var wanted = Math.Min( count, placements.Count - copies.Count );
			if ( sample is not null ) start = StackClock.Now();
			var room = StackSandboxLimits.Room( Owner, Source, Request, wanted );
			if ( sample is not null ) sample.RoomMs = StackClock.Now() - start;
			var placed = 0;
			var denied = false;

			try
			{
				while ( placed < room )
				{
					if ( placed > 0 && budget is not null )
					{
						// Commit the previous copy only if another can start. At cutoff the
						// final charge must cover that copy and its mandatory batch report.
						var next = budget.Mark();
						var elapsed = Math.Max( 0.0, next - mark );
						if ( budget.Skipped || ( budget.LimitMs > 0 && budget.Spent + elapsed >= budget.LimitMs ) ) break;
						budget.ChargeMs( elapsed );
						mark = next;
					}

					var previous = copies.Count == 0 ? Source : copies[copies.Count - 1];
					if ( !Allowed( Owner, OriginalHit, Source, previous, Request ) )
					{
						denied = true;
						break;
					}
					PlaceNext( sample );
					placed++;
				}
			}
			finally
			{
				if ( sample is not null ) start = StackClock.Now();
				Flush();
				if ( sample is not null ) sample.CallbacksMs += StackClock.Now() - start;
			}

			if ( denied )
			{
				Finish();
				return true;
			}

			// Only a step that placed all the room it had is short of room; one the lane cut off goes on.
			if ( placed == room && room < wanted )
			{
				var full = StackSandboxLimits.Check( Owner, Source, Request, 1 );
				if ( full is not null ) StackRefuse.Send( Owner, full.Reason, full.Tokens );
				Finish();
				return true;
			}

			if ( copies.Count >= placements.Count ) Finish();
			return Done;
		}
		catch
		{
			// Keep the queued job’s failure cleanup inside its last charge. Stop is idempotent.
			if ( budget is not null ) Stop();
			throw;
		}
		finally
		{
			// Include filtering, the completion notice and callbacks even when a callback throws.
			if ( budget is not null ) budget.Charge( mark );
		}
	}

	/// <summary>
	/// Reports this step's copies in one <see cref="StackJobEvents.Placed"/> call (so they are counted
	/// and added to the undo entry once per step, not once per copy), then forgets them.
	/// </summary>
	void Flush()
	{
		if ( stepCopies.Count == 0 ) return;

		try
		{
			Events.Placed?.Invoke( stepCopies );
		}
		finally
		{
			stepCopies.Clear();
		}
	}

	/// <summary>
	/// Ends the job now, keeping the copies placed so far. Never throws: the job is done even when its
	/// end callbacks fail (that is logged), so stopping one job can't stop the host from stopping others.
	/// </summary>
	public void Stop()
	{
		if ( Done ) return;

		try
		{
			Finish();
		}
		catch ( Exception e )
		{
			Done = true;
			Log.Warning( $"Stack: a stack could not finish cleanly: {e.Message}" );
		}
	}

	// Copying the prop and attaching a joint to an existing body are distinct permissions.
	public static bool Allowed( Connection caller, GameObject hit, GameObject source, GameObject previous, StackRequest request )
	{
		if ( !Usable( source ) || (hit != source && (!Usable( hit ) || StackSource.Find( hit ) != source)) ) return false;
		if ( caller is not null && (!OwnableExtensions.HasAccess( source, caller ) ||
			(hit != source && !OwnableExtensions.HasAccess( hit, caller ))) ) return false;
		var joinsPrevious = request.Weld == StackWeld.Chain || request.NoCollide;
		if ( joinsPrevious && previous != source && (!Usable( previous ) ||
			(caller is not null && !OwnableExtensions.HasAccess( previous, caller ))) ) return false;
		if ( StackBuildGuard.Current() is null ) return StackRequest.Permitted( request.Weld, request.NoCollide );
		if ( !StackBuildGuard.Allows( caller, source, true ) ||
			(hit != source && !StackBuildGuard.Allows( caller, hit, true )) ) return false;
		if ( request.Weld == StackWeld.Original && !StackBuildGuard.Allows( caller, source, false ) ) return false;
		if ( joinsPrevious && (previous != source || request.Weld != StackWeld.Original) &&
			!StackBuildGuard.Allows( caller, previous, false ) ) return false;
		return StackRequest.Permitted( request.Weld, request.NoCollide ) &&
			Usable( source ) && Usable( hit ) && StackSource.Find( hit ) == source &&
			(!joinsPrevious || Usable( previous ));
	}

	bool CanContinue()
	{
		// The original must still be a prop with a model the owner may use: it can change between ticks.
		if ( !Usable( Source ) || StackSource.Find( Source ) != Source ) return false;
		if ( Owner is not null && !OwnableExtensions.HasAccess( Source, Owner ) ) return false;
		if ( Events.Alive is not null && !Events.Alive() ) return false;
		if ( copies.Count == 0 ) return true;

		// The newest copy (the next one welds to it), then a rolling window of the older ones.
		if ( !Usable( copies[copies.Count - 1] ) ) return false;
		var checks = Math.Min( CopiesCheckedPerStep, copies.Count - 1 );
		for ( var i = 0; i < checks; i++ )
		{
			if ( checkCursor >= copies.Count - 1 ) checkCursor = 0;
			if ( !Usable( copies[checkCursor] ) ) return false;
			checkCursor++;
		}

		return true;
	}

	// A callback can retire a source or joint endpoint between copies in the same slice.
	// Another addon's undo marks the root NotSaved without entering Stack's own queue.
	static bool Usable( GameObject target ) => target.IsValid() && !StackTool.Leaving( target ) && !StackRemoval.IsPending( target );

	void PlaceNext( StackJobSlice sample )
	{
		var index = copies.Count;
		var previous = index == 0 ? Source : copies[index - 1];
		var start = sample is null ? 0.0 : StackClock.Now();
		var copy = StackCopier.Spawn( Source, placements[index], Request, Owner );
		if ( sample is not null ) sample.SpawnMs += StackClock.Now() - start;
		copies.Add( copy );
		stepCopies.Add( copy );

		if ( sample is not null ) start = StackClock.Now();
		if ( Request.Weld == StackWeld.Chain )
			StackConstraints.Weld( copy, previous, !Request.NoCollide, Owner );
		else if ( Request.Weld == StackWeld.Original )
			StackConstraints.Weld( copy, Source, !Request.NoCollide, Owner );

		// A chain weld already joins this pair with collision off, so a filter would be a second
		// networked object for the same thing. Welds to the original pair other props, so keep it there.
		if ( Request.NoCollide && Request.Weld != StackWeld.Chain )
			StackConstraints.NoCollide( copy, previous, Owner );

		if ( sample is not null )
		{
			sample.WeldMs += StackClock.Now() - start;
			start = StackClock.Now();
		}
		Events.Spawned?.Invoke( copy, placements.Count - copies.Count );
		if ( sample is not null ) sample.CallbacksMs += StackClock.Now() - start;
	}

	void Finish()
	{
		var sample = Profile?.Current;
		var start = sample is null ? 0.0 : StackClock.Now();
		Done = true;

		var placed = new List<GameObject>();
		foreach ( var copy in copies )
			if ( copy.IsValid() ) placed.Add( copy );

		// A stack that took more than one tick finishes later than the click, so say so.
		if ( ticks > 1 && placed.Count > 0 && Owner is not null )
		{
			Sandbox.UI.Notices.SendLocalizedNotice( Owner, "check_circle", StackLook.Accent, "#stack.done",
				new Dictionary<string, string> { { "count", placed.Count.ToString() } }, 3 );
		}

		// Finish includes filtering and notice delivery. The final callback is counted once with the others.
		if ( sample is not null )
		{
			sample.FinishMs = StackClock.Now() - start;
			start = StackClock.Now();
		}
		Events.Finished?.Invoke( placed );
		if ( sample is not null ) sample.CallbacksMs += StackClock.Now() - start;
	}
}
