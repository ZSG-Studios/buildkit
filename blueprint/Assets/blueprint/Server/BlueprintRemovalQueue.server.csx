// Blueprint owns this host queue because later undos must not overtake earlier batches.
// Each handover keeps its own timestamp and releases roots in reverse creation order.
public sealed class BlueprintRemovalBatch
{
	public readonly double StartedMs = BlueprintClock.Now();
	public readonly List<GameObject> Roots = new();
}

/// <summary>
/// Removes Blueprint's big batches of objects (undo of a big paste or stack, a cancelled job) a few
/// at a time, so no single frame destroys hundreds of objects. <see cref="Take"/> makes the roots
/// inert at once (NotSaved, disabled) and <see cref="Step"/> serves owners in rotation, oldest batch
/// first and newest root first within a batch, inside the addon's Removal lane and its per-step object cap.
/// <para>
/// Inert in one call per root: the queue sets <see cref="GameObjectFlags.NotSaved"/> and disables
/// the root. Enabled applies to the whole subtree, so from the frame of hand-over nothing under the
/// root renders, updates, simulates or collides (every component's <c>Active</c> is false), and a
/// physics trace passes through it. Enabled is a networked property, so clients see the objects
/// vanish at once instead of freezing in the air (what a real client sees needs a -joinlocal
/// check). The hand-over therefore costs a small constant per root — about 5 µs measured (NotSaved
/// ~1 µs, the disable ~3.5 µs: that is the engine deactivating the body, and freezing bodies
/// instead would still leave the root visible and colliding) — instead of walking the bodies,
/// whose cost grew with the scene.
/// </para>
/// <para>
/// The object cap holds per fixed step, not per call. The queue counts what it destroyed in the
/// removal lane's current window (since the budget's last <see cref="BlueprintTickBudget.Begin"/>,
/// which the addon's fixed update opens once per step), so several <see cref="Take"/> bursts and
/// <see cref="Step"/> calls inside one step together destroy at most <c>maxObjects</c>, counting
/// descendants and ManualLink partners. A root that would pass the cap waits for the next step,
/// unless it is the window's first. The next Begin starts a fresh cap, and a burst between steps
/// spends what is left of the running window instead of getting a new one. A burst outside any fixed
/// step (an undo handler, an RPC) also carries its time into the lane's next window through
/// <see cref="BlueprintTickBudget.ChargeOutside"/>, because that Begin would otherwise drop it.
/// </para>
/// <para>
/// Whole roots are destroyed with <c>Destroy()</c>: the engine's docs don't say DestroyImmediate
/// networks the destroy the same way, so the queue doesn't use it. Destroy marks the root at once
/// (IsDestroyed is true) and does the real work at the start of the next frame, untimed; the
/// per-step object cap is what bounds that cost.
/// </para>
/// <para>
/// No tag is used, so nothing stale is ever saved. A script hotload loses the queue (dev only): the
/// roots stay disabled and NotSaved until the scene ends.
/// </para>
/// </summary>
public sealed class BlueprintRemovalQueue
{
	readonly HashSet<GameObject> pending = new();
	readonly Dictionary<Guid, Queue<BlueprintRemovalBatch>> byOwner = new();
	readonly BlueprintOwnerRing ring = new();
	// Reused by the descendant walk.
	readonly List<GameObject> walk = new();
	// The step's object window: what this queue destroyed since the lane budget's last Begin. The
	// addon's next fixed step (a new Begin) starts a fresh cap.
	BlueprintTickBudget windowBudget;
	long windowWindows = -1;
	long windowObjects;
	bool immediate;
	bool reservedInWindow;

	/// <summary>
	/// True while <see cref="Step"/> or <see cref="Flush"/> runs. A <see cref="Take"/> made then
	/// (re-entry from a component's OnDisabled or OnDestroy) only queues. Tests set it to check that.
	/// </summary>
	public bool Draining { get; set; }

	/// <summary>
	/// Roots handed over (lifetime).
	/// </summary>
	public long Taken { get; set; }

	/// <summary>
	/// Roots destroyed (lifetime).
	/// </summary>
	public long Destroyed { get; set; }

	/// <summary>
	/// Objects destroyed, counting descendants and ManualLink partners (lifetime).
	/// </summary>
	public long ObjectsDestroyed { get; set; }

	/// <summary>
	/// Roots waiting to be destroyed.
	/// </summary>
	public int PendingCount => pending.Count;

	/// <summary>
	/// Owners with roots waiting.
	/// </summary>
	public int OwnerCount => ring.Count;

	/// <summary>Age of the oldest pending handover, including skipped steps.</summary>
	public double OldestElapsedSeconds
	{
		get
		{
			if ( pending.Count == 0 ) return 0;
			var now = BlueprintClock.Now();
			var oldest = now;
			foreach ( var batches in byOwner.Values )
				if ( batches.Count > 0 ) oldest = Math.Min( oldest, batches.Peek().StartedMs );
			return (now - oldest) / 1000.0;
		}
	}

	/// <summary>The deadline is diagnostic only. All removals still use the same lane.</summary>
	public bool Overdue => OldestElapsedSeconds >= BlueprintPolicy.MaxRemovalSeconds;

	/// <summary>
	/// Snapshot mass cleanup membership using native collections. Reserve each root once,
	/// without running component callbacks on the submitting frame. Step budgets both
	/// deactivation and destruction. Invalidated entries retire on their owner's turn.
	/// </summary>
	public void EnqueueBulk( IReadOnlyList<GameObject> roots, Guid owner )
	{
		if ( roots is null || roots.Count == 0 ) return;
		var fresh = new HashSet<GameObject>( roots );
		fresh.Remove( null );
		if ( pending.Count > 0 ) fresh.ExceptWith( pending );
		if ( fresh.Count == 0 ) return;
		if ( !byOwner.TryGetValue( owner, out var batches ) )
		{
			batches = new Queue<BlueprintRemovalBatch>();
			byOwner[owner] = batches;
			ring.Add( owner );
		}
		var batch = new BlueprintRemovalBatch();
		batch.Roots.AddRange( fresh );
		batches.Enqueue( batch );
		pending.UnionWith( fresh );
		Taken += fresh.Count;
	}

	/// <summary>
	/// Hands <paramref name="roots"/> (in creation order) to the queue for <paramref name="owner"/>:
	/// each valid root not already pending is marked NotSaved and disabled, so its whole subtree is
	/// inert from this frame (nothing under it renders, updates, simulates or collides), and it is
	/// queued. Then, unless the queue is draining, one <see cref="Step"/> runs at once inside the
	/// current window as the burst; outside a fixed step (between BeginTick and EndTick) its time is
	/// also carried into the lane's next window. Returns how many roots were taken; at 32 or more the
	/// caller sends its 'removing' notice with that count.
	/// </summary>
	public int Take( IEnumerable<GameObject> roots, Guid owner, BlueprintTickBudget budget, int maxObjects )
	{
		var taken = 0;
		BlueprintRemovalBatch batch = null;
		var nested = Draining;
		// Publish the batch before disabling roots. OnDisabled can enqueue another undo,
		// but must not drain a partially collected batch.
		Draining = true;
		try
		{
			if ( roots is not null )
			{
				foreach ( var root in roots )
				{
					if ( !root.IsValid() || root.IsDestroyed ) continue;
					if ( !pending.Add( root ) )
					{
						// Direct undo takes precedence even when a bulk request arrived first.
						root.Flags |= GameObjectFlags.NotSaved;
						if ( root.Enabled ) root.Enabled = false;
						continue;
					}
					if ( batch is null )
					{
						if ( !byOwner.TryGetValue( owner, out var batches ) )
						{
							batches = new Queue<BlueprintRemovalBatch>();
							byOwner[owner] = batches;
							ring.Add( owner );
						}
						batch = new BlueprintRemovalBatch();
						batches.Enqueue( batch );
					}
					batch.Roots.Add( root );
					taken++;
					root.Flags |= GameObjectFlags.NotSaved;
					root.Enabled = false;
				}
			}
		}
		finally
		{
			Draining = nested;
		}
		Taken += taken;
		if ( !Draining && budget is not null )
		{
			var mark = BlueprintClock.Now();
			Step( budget, maxObjects );
			// Between fixed steps the burst's time would vanish with the window it ran in (the next
			// Begin overwrites the spend), so carry it into the lane's next window.
			if ( !BlueprintTickMeter.State().InTick ) budget.ChargeOutside( BlueprintClock.Now() - mark );
		}
		return taken;
	}

	void UpdateWindow( BlueprintTickBudget budget )
	{
		if ( windowBudget == budget && windowWindows == budget.Windows ) return;
		windowBudget = budget;
		windowWindows = budget.Windows;
		windowObjects = 0;
		reservedInWindow = false;
	}

	/// <summary>
	/// Reserves the entire immediate removal before any writes. Unlike a queued root it must
	/// fit even in an empty window. While reserved, callbacks can enqueue but cannot drain.
	/// </summary>
	public bool TryBeginImmediate( BlueprintTickBudget budget, int maxObjects, int count )
	{
		if ( Draining || budget is null || count <= 0 || !budget.Has() ) return false;
		// Only the queue driver can replace a lane. A request cannot open its own window.
		if ( windowBudget is not null && budget != windowBudget ) return false;
		if ( maxObjects > 0 && count > maxObjects ) return false;
		UpdateWindow( budget );
		if ( maxObjects > 0 && windowObjects + count > maxObjects ) return false;
		windowObjects += count;
		reservedInWindow = true;
		immediate = true;
		Draining = true;
		return true;
	}

	/// <summary>
	/// Call in finally after a successful reservation. Keep the reserved count even if a
	/// callback failed partway through the work.
	/// </summary>
	public void EndImmediate( BlueprintTickBudget budget, double elapsed )
	{
		if ( !immediate || budget != windowBudget ) return;
		try
		{
			budget.ChargeMs( elapsed );
			if ( !BlueprintTickMeter.State().InTick ) budget.ChargeOutside( elapsed );
		}
		finally
		{
			immediate = false;
			Draining = false;
		}
	}

	/// <summary>
	/// Destroys queued roots while <paramref name="budget"/> has time and the step's object window
	/// (what this queue destroyed since the budget's last Begin) is under
	/// <paramref name="maxObjects"/> (0 or less: no cap), one root per owner turn, each owner's
	/// oldest batch first. A root that would pass the cap waits for the next step, unless it is the
	/// window's first; the walk that counts a refused root's objects is charged to the lane too.
	/// Returns the objects destroyed.
	/// </summary>
	public int Step( BlueprintTickBudget budget, int maxObjects )
	{
		if ( Draining || budget is null ) return 0;
		// A different lane cannot erase a reservation via Step or a nested Take. Preserve
		// ordinary driver replacement for queued work and after the original window ends.
		if ( windowBudget is not null && budget != windowBudget && windowBudget.Windows == windowWindows
			&& ( reservedInWindow || ( windowObjects > 0 && ring.Count == 0 ) ) ) return 0;
		UpdateWindow( budget );
		var objects = 0;
		var probe = 0;
		var misses = 0;
		Draining = true;
		try
		{
			while ( ring.Count > 0 && budget.Has() && ( maxObjects <= 0 || windowObjects < maxObjects ) )
			{
				// Preserve first turn for a root that needs a fresh window. Look for
				// smaller work behind it, stopping after a complete pass without progress.
				if ( probe >= ring.Count )
				{
					if ( ring.Count == 1 || misses >= ring.Count - 1 ) break;
					probe = 1;
				}
				var mark = budget.Mark();
				try
				{
					var owner = ring.At( probe );
					var batches = byOwner[owner];
					var list = batches.Peek().Roots;
					var index = list.Count - 1;
					var root = list[index];
					if ( root.IsValid() && !root.IsDestroyed )
					{
						var n = Count( root );
						if ( maxObjects > 0 && windowObjects > 0 && windowObjects + n > maxObjects )
						{
							if ( probe > 0 ) misses++;
							probe++;
							continue;
						}

						// Keep the original batch entry until Destroy succeeds. Reserve
						// capacity first in case a failed call partially retires the root.
						windowObjects += n;
						if ( root.Enabled || (root.Flags & GameObjectFlags.NotSaved) == 0 )
						{
							root.Flags |= GameObjectFlags.NotSaved;
							root.Enabled = false;
						}
						if ( root.IsValid() && !root.IsDestroyed ) root.Destroy();
						objects += n;
						Destroyed++;
						ObjectsDestroyed += n;
					}

					misses = 0;
					list.RemoveAt( index );
					pending.Remove( root );
					if ( list.Count == 0 ) batches.Dequeue();
					if ( probe == 0 ) ring.Served( owner );
					else if ( batches.Count > 0 ) probe++;
					if ( batches.Count == 0 )
					{
						byOwner.Remove( owner );
						ring.Remove( owner );
					}
				}
				finally
				{
					budget.Charge( mark );
				}
			}
		}
		finally
		{
			Draining = false;
		}
		return objects;
	}

	/// <summary>
	/// Whether <paramref name="go"/> (or its root) is waiting to be removed. Selectors and target
	/// checks refuse it.
	/// </summary>
	public bool IsPending( GameObject go ) => go.IsValid() && pending.Count > 0 && ( pending.Contains( go.Root ) || pending.Contains( go ) );

	/// <summary>
	/// Destroys everything queued at once. Scene end and tests only. Returns the roots destroyed.
	/// </summary>
	public int Flush()
	{
		if ( immediate ) return 0;
		var roots = 0;
		Draining = true;
		try
		{
			foreach ( var root in pending )
			{
				if ( !root.IsValid() || root.IsDestroyed ) continue;
				var n = Count( root );
				root.Destroy();
				roots++;
				Destroyed++;
				ObjectsDestroyed += n;
			}
			pending.Clear();
			byOwner.Clear();
			ring.Clear();
		}
		finally
		{
			Draining = false;
		}
		return roots;
	}

	/// <summary>
	/// Drops queued roots that aren't in <paramref name="scene"/> (or are gone), for a scene change.
	/// </summary>
	public void Forget( Scene scene )
	{
		pending.RemoveWhere( ( GameObject go ) => !go.IsValid() || go.IsDestroyed || go.Scene != scene );
		foreach ( var batches in byOwner.Values )
		{
			var count = batches.Count;
			for ( var i = 0; i < count; i++ )
			{
				var batch = batches.Dequeue();
				batch.Roots.RemoveAll( ( GameObject go ) => !go.IsValid() || go.IsDestroyed || go.Scene != scene );
				if ( batch.Roots.Count > 0 ) batches.Enqueue( batch );
			}
		}
		foreach ( var pair in byOwner )
		{
			if ( pair.Value.Count == 0 ) ring.Remove( pair.Key );
		}
		var empty = byOwner.Where( pair => pair.Value.Count == 0 ).Select( pair => pair.Key ).ToList();
		foreach ( var owner in empty ) byOwner.Remove( owner );
	}

	/// <summary>
	/// Empties the queue without destroying anything, and zeroes the counters. Tests only.
	/// </summary>
	public void Clear()
	{
		pending.Clear();
		byOwner.Clear();
		ring.Clear();
		walk.Clear();
		immediate = false;
		reservedInWindow = false;
		Draining = false;
		Taken = 0;
		Destroyed = 0;
		ObjectsDestroyed = 0;
		windowBudget = null;
		windowWindows = -1;
		windowObjects = 0;
	}

	// The objects destroying root takes with it: itself, every descendant (an iterative walk), and
	// the partner of each ManualLink under it, which dies the frame after.
	int Count( GameObject root )
	{
		var n = 0;
		walk.Clear();
		walk.Add( root );
		while ( walk.Count > 0 )
		{
			var go = walk[walk.Count - 1];
			walk.RemoveAt( walk.Count - 1 );
			n++;
			if ( go.Components.Get<ManualLink>( FindMode.EverythingInSelf ) is not null ) n++;
			var children = go.Children;
			for ( var i = 0; i < children.Count; i++ )
			{
				if ( children[i].IsValid() ) walk.Add( children[i] );
			}
		}
		return n;
	}
}
