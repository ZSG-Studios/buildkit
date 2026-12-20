//
// Generated from shared/server/RemovalQueue.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Host only: lives in blueprint/Assets/blueprint/Server and is never sent to clients.
//

/// <summary>
/// Removes Blueprint's big batches of objects (undo of a big paste or stack, a cancelled job) a few
/// at a time, so no single frame destroys hundreds of objects. <see cref="Take"/> makes the roots
/// inert at once (NotSaved, disabled) and <see cref="Step"/> destroys them, newest first, owner by
/// owner, inside the addon's Removal lane and its per-step object cap.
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
	// Per owner, in creation order: used as a stack, so the newest go first.
	readonly Dictionary<Guid, List<GameObject>> byOwner = new();
	readonly BlueprintOwnerRing ring = new();
	// Reused by the descendant walk.
	readonly List<GameObject> walk = new();
	// The step's object window: what this queue destroyed since the lane budget's last Begin. The
	// addon's next fixed step (a new Begin) starts a fresh cap.
	BlueprintTickBudget windowBudget;
	long windowWindows = -1;
	int windowObjects;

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
		if ( roots is not null )
		{
			foreach ( var root in roots )
			{
				if ( !root.IsValid() || root.IsDestroyed ) continue;
				if ( !pending.Add( root ) ) continue;
				root.Flags |= GameObjectFlags.NotSaved;
				// One call inert for the whole subtree: the engine applies Enabled to every
				// descendant, so nothing under it is drawn, ticks, simulates or collides, and a
				// client sees the object vanish at once instead of freezing in the air.
				root.Enabled = false;
				if ( !byOwner.TryGetValue( owner, out var list ) )
				{
					list = new List<GameObject>();
					byOwner[owner] = list;
					ring.Add( owner );
				}
				list.Add( root );
				taken++;
			}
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

	/// <summary>
	/// Destroys queued roots while <paramref name="budget"/> has time and the step's object window
	/// (what this queue destroyed since the budget's last Begin) is under
	/// <paramref name="maxObjects"/> (0 or less: no cap), one root per owner turn, each owner's
	/// newest first. A root that would pass the cap waits for the next step, unless it is the
	/// window's first; the walk that counts a refused root's objects is charged to the lane too.
	/// Returns the objects destroyed.
	/// </summary>
	public int Step( BlueprintTickBudget budget, int maxObjects )
	{
		if ( Draining || budget is null ) return 0;
		if ( windowBudget != budget || windowWindows != budget.Windows )
		{
			windowBudget = budget;
			windowWindows = budget.Windows;
			windowObjects = 0;
		}
		var objects = 0;
		Draining = true;
		try
		{
			while ( ring.Count > 0 && budget.Has() && ( maxObjects <= 0 || windowObjects < maxObjects ) )
			{
				var owner = ring.At( 0 );
				if ( !byOwner.TryGetValue( owner, out var list ) || list.Count == 0 )
				{
					byOwner.Remove( owner );
					ring.Remove( owner );
					continue;
				}

				var root = list[list.Count - 1];
				list.RemoveAt( list.Count - 1 );
				if ( !root.IsValid() || root.IsDestroyed )
				{
					pending.Remove( root );
				}
				else
				{
					var mark = budget.Mark();
					var n = Count( root );
					if ( maxObjects > 0 && windowObjects > 0 && windowObjects + n > maxObjects )
					{
						list.Add( root );
						budget.Charge( mark );
						break;
					}

					root.Destroy();
					budget.Charge( mark );
					pending.Remove( root );
					windowObjects += n;
					objects += n;
					Destroyed++;
					ObjectsDestroyed += n;
				}

				ring.Served( owner );
				if ( list.Count == 0 )
				{
					byOwner.Remove( owner );
					ring.Remove( owner );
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
		foreach ( var list in byOwner.Values )
		{
			list.RemoveAll( ( GameObject go ) => !go.IsValid() || go.IsDestroyed || go.Scene != scene );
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
