//
// Host only. Keeps two wired roots in one contraption.
//

/// <summary>
/// Joins the two roots a Circuit wire runs between into one contraption for Sandbox's Duplicator,
/// undo and remover, without making an object per wire: at most one ManualLink pair per unordered
/// root pair, made only when the roots are not already joined the way
/// <see cref="LinkedGameObjectBuilder"/> walks them (joints, or a ManualLink pair anybody made).
/// The pair is tagged <c>circuit_group</c> and sentinel-stamped (each end's
/// <see cref="ManualLink"/> points at itself with empty signal ids), which blocks Sandbox's own
/// wiring stamp from reusing it as a stock wire and marks it as Circuit's to release.
/// <para>
/// A root pair's group link is released (the pair destroyed) only when it is still tagged and
/// stamped and no live wire remains between the roots. Releases are queued and drained here in
/// the grouping lane, a few a step. Pairs are never removed because a joint appeared: the pair is
/// redundant then, not harmful.
/// </para>
/// <para>
/// The sweep asks <see cref="Verify"/> for each wired component: it re-Ensures the component's
/// distinct source roots (so a paste, a save load or a removed joint gets its pair), charging each
/// check against the grouping budget (GroupMsPerTick, at most GroupChecksPerTick checks a step);
/// what doesn't fit one step happens over the next ones (making a pair costs about a millisecond
/// and a half — two new objects — so a burst of wiring grows its pairs a few a step). The sweep
/// also keeps a per-component joint-count stamp that tells <see cref="CircuitWireMigration"/> when
/// a root has settled for two visits, so legacy pairs are migrated only once a contraption has
/// stopped changing.
/// </para>
/// </summary>
public static class CircuitGrouping
{
	/// <summary>
	/// The tag on a group pair's two objects.
	/// </summary>
	public const string Tag = "circuit_group";

	/// <summary>
	/// The name of a group pair's two objects (the same name the old per-wire links used).
	/// </summary>
	public const string ObjectName = "circuit_link";

	/// <summary>
	/// Neighbours gathered for one root before <see cref="JointGrouped"/> gives up and treats the
	/// roots as grouped (a hub that big is joined well enough; a missing pair only costs the
	/// Duplicator's walk, which finds the joints itself).
	/// </summary>
	public const int NeighbourCap = 128;

	/// <summary>
	/// Whether two roots are joined well enough that a group pair would be redundant: directly by
	/// a joint, through one shared joint neighbour, or too big to walk. Only joints and
	/// neighbours the Duplicator's own walk would accept count (no world, no map, no players, no
	/// inactive or broken joints).
	/// </summary>
	public static bool JointGrouped( GameObject a, GameObject b )
	{
		if ( a is null || b is null || a == b ) return true;

		var state = State();
		if ( Neighbours( a, state.NeighbourScratch ) ) return true;
		foreach ( var root in state.NeighbourScratch )
		{
			if ( root == b ) return true;
		}

		// Directly joined the other way round (a Joint component lives on one side only), or
		// through one shared neighbour: both welded to the same plate, say.
		if ( Neighbours( b, state.NeighbourScratchB ) ) return true;
		foreach ( var root in state.NeighbourScratchB )
		{
			if ( root == a || state.NeighbourScratch.Contains( root ) ) return true;
		}

		return false;
	}

	/// <summary>
	/// Whether the roots a wire runs between are already one contraption (joints, or any
	/// ManualLink pair between them — a stock pair counts), and makes the group pair when they
	/// aren't. The time goes to the grouping lane's window, or into the next one when it runs
	/// between steps (a wire made by a tool). Does nothing for a same-root wire.
	/// </summary>
	public static void Ensure( GameObject a, GameObject b )
	{
		if ( a is null || b is null || a == b || a.Scene is null ) return;

		var state = State();
		var budget = state.Grouping;
		var mark = budget.Mark();
		EnsureChecked( a, b, state );
		var took = Math.Max( 0.0, CircuitClock.Now() - mark );

		if ( state.Stepping ) budget.Charge( mark );
		else budget.ChargeOutside( took );
	}

	// Ensure without the charging, so the sweep can count checks and refuse them by budget.
	static void EnsureChecked( GameObject a, GameObject b, CircuitSystemState state )
	{
		var policy = CircuitPolicy.Current();
		if ( policy.GroupChecksPerTick > 0 && state.GroupChecks >= policy.GroupChecksPerTick ) return;
		if ( state.Stepping && !state.Grouping.Has() ) return;

		state.GroupChecks++;
		var mark = state.Grouping.Mark();

		if ( !HasPair( a, b, null ) && !( policy.GroupByJoints && JointGrouped( a, b ) ) )
		{
			// Making a pair costs about a millisecond and a half (two new objects). The step's
			// first pair always goes — it is the lane's one admitted item, and cheap re-checks
			// must not starve it — later pairs only while the lane still has time.
			if ( state.Stepping && state.GroupPairs > 0 && !state.Grouping.Has() )
			{
				state.Grouping.Charge( mark );
				return;
			}

			state.GroupPairs++;
			MakePair( a, b );
		}

		state.Grouping.Charge( mark );
	}

	/// <summary>
	/// Whether any ManualLink pair joins the two roots already: a tagged group pair, or a pair
	/// anybody else made (a stock Sandbox wire pair counts — its root pair groups the roots too).
	/// <paramref name="except"/> is left out (the migration asks about a legacy wire's own pair).
	/// A pair under a root that is on its way out (pending removal) doesn't count.
	/// </summary>
	public static bool HasPair( GameObject a, GameObject b, GameObject except )
	{
		if ( a is null || b is null ) return false;

		foreach ( var child in a.Children )
		{
			if ( !child.IsValid() || child == except ) continue;
			var link = child.Components.Get<ManualLink>( FindMode.EverythingInSelf );
			if ( link is null || !link.Body.IsValid() ) continue;
			if ( link.Body.Root != b ) continue;
			if ( CircuitLimits.IsPendingRoot( child ) ) continue;
			return true;
		}

		return false;
	}

	/// <summary>
	/// Makes one group pair: a <see cref="ManualLink"/> object under each root pointing at the
	/// other, tagged, sentinel-stamped, owned by the target root's owner. Not networked: the
	/// Duplicator, undo, remover and cleanup that read the pairs all run on the host, and spawning
	/// a pair measured 1-3 ms on the harness — the objects themselves cost microseconds. (Clients
	/// draw wires from the target's synced WireSources, not from the pairs.)
	/// </summary>
	static void MakePair( GameObject a, GameObject b )
	{
		var first = new GameObject( a, false, ObjectName );
		var second = new GameObject( b, false, ObjectName );
		first.Flags |= GameObjectFlags.NotNetworked;
		second.Flags |= GameObjectFlags.NotNetworked;
		first.NetworkMode = NetworkMode.Never;
		second.NetworkMode = NetworkMode.Never;
		first.Tags.Add( Tag );
		second.Tags.Add( Tag );

		var firstLink = first.AddComponent<ManualLink>();
		var secondLink = second.AddComponent<ManualLink>();
		firstLink.Body = second;
		secondLink.Body = first;
		Stamp( firstLink, secondLink );
		Stamp( secondLink, firstLink );

		var owner = CircuitChipSystem.OwnerOf( b );
		if ( owner is not null )
		{
			Ownable.Set( first, owner );
			Ownable.Set( second, owner );
		}

		first.Enabled = true;
		second.Enabled = true;
	}

	/// <summary>
	/// The sentinel stamp: the link points at itself and its partner with empty signal ids, so
	/// Sandbox's wiring stamp sees it as taken and Sandbox's destroy path has no real wire to
	/// cut. Pinned by CircuitProbeTests.
	/// </summary>
	public static void Stamp( ManualLink link, ManualLink partner )
	{
		link.SignalSource = link;
		link.SignalTarget = partner;
		link.SignalOutputId = "";
		link.SignalInputId = "";
	}

	/// <summary>
	/// Whether a ManualLink carries Circuit's sentinel stamp.
	/// </summary>
	public static bool IsStamped( ManualLink link ) => link is not null
		&& link.SignalSource == link
		&& link.SignalTarget.IsValid()
		&& string.IsNullOrEmpty( link.SignalOutputId )
		&& string.IsNullOrEmpty( link.SignalInputId );

	/// <summary>
	/// Queues the roots' group pair for release after the last wire between them went. Finds the
	/// pair now (a tagged, stamped ManualLink pair under the roots) so the drain only has to
	/// re-check it; nothing is destroyed here.
	/// </summary>
	public static void Release( GameObject a, GameObject b )
	{
		if ( a is null || b is null || a == b ) return;

		var state = State();
		if ( state.GroupQueue.Count >= MaxQueue ) return;

		foreach ( var child in a.Children )
		{
			if ( !child.IsValid() || !child.Tags.Has( Tag ) ) continue;
			var link = child.Components.Get<ManualLink>( FindMode.EverythingInSelf );
			if ( link is null || !link.Body.IsValid() || link.Body.Root != b ) continue;
			if ( !state.GroupQueued.Add( child ) ) return;
			state.GroupQueue.Enqueue( child );
			return;
		}
	}

	/// <summary>
	/// The release queue holds at most this many pairs; a busier server releases the rest as the
	/// queue drains (nothing is lost: the sweep re-Ensures nothing, and a pair that stays is
	/// harmless grouping).
	/// </summary>
	public const int MaxQueue = 512;

	/// <summary>
	/// Drains the release queue in the grouping lane: a queued pair is destroyed only when it is
	/// still tagged and stamped and no live wire remains between its roots. Runs every step,
	/// catch-up steps included: the queue is small and destroying it is what keeps a cleaned-up
	/// contraption from keeping its pair objects alive.
	/// </summary>
	public static void StepDrain()
	{
		var state = State();
		var queue = state.GroupQueue;
		if ( queue.Count == 0 ) return;

		var budget = state.Grouping;
		var cap = DrainChecks();
		while ( queue.Count > 0 && budget.Has() && state.GroupChecks < cap )
		{
			var link = queue.Dequeue();
			state.GroupQueued.Remove( link );

			state.GroupChecks++;
			var mark = budget.Mark();
			if ( MayRelease( link ) ) link.Destroy();
			budget.Charge( mark );
		}
	}

	/// <summary>
	/// The most release checks one step makes (the drain shares GroupChecksPerTick with the sweep's
	/// grouping checks when the policy caps it, and never goes under this on its own).
	/// </summary>
	public static int DrainChecks() => Math.Max( 8, CircuitPolicy.Current().GroupChecksPerTick );

	// Whether a queued pair may go: still there, tagged and stamped, and no live wire is left
	// between the two roots (a hijacked legacy pair — tagged but carrying a real stock wire, or
	// unstamped — is never Circuit's to destroy).
	static bool MayRelease( GameObject link )
	{
		if ( !link.IsValid() || link.IsDestroyed || !link.Tags.Has( Tag ) ) return false;

		var manual = link.Components.Get<ManualLink>( FindMode.EverythingInSelf );
		if ( manual is null || !IsStamped( manual ) ) return false;

		var partner = manual.Body;
		if ( !partner.IsValid() || partner.IsDestroyed ) return false;

		return !LiveWireBetween( link.Root, partner.Root );
	}

	// Whether any live Circuit wire still runs between the two roots (either direction).
	static bool LiveWireBetween( GameObject a, GameObject b )
	{
		return HasLiveWireFrom( a, b ) || HasLiveWireFrom( b, a );
	}

	static bool HasLiveWireFrom( GameObject root, GameObject otherRoot )
	{
		foreach ( var component in root.Components.GetAll<CircuitComponent>( FindMode.EverythingInSelf | FindMode.EverythingInDescendants ) )
		{
			if ( !component.IsValid() ) continue;

			foreach ( var wire in component.Wires )
			{
				if ( wire is null || !wire.IsLive ) continue;
				var source = wire.Source?.GameObject;
				if ( source is not null && source.Root == otherRoot ) return true;
			}
		}

		return false;
	}

	/// <summary>
	/// The sweep's hook for one wired component: re-Ensures a group pair to each distinct source
	/// root (a check against GroupChecksPerTick and the lane each), and keeps the joint-count
	/// stamp (<see cref="CircuitSystemState.GroupVerified"/>, how many visits in a row agree in
	/// <see cref="CircuitSystemState.GroupStable"/>) that tells the migration lane the root has
	/// settled. The stamp never skips the ensures: a root whose pairs are still missing has an
	/// unchanged stamp, and skipping on it would deadlock the missing pairs. Ensuring is cheap
	/// when a pair or joints already join the roots; the real time goes into making a missing one.
	/// </summary>
	public static void Verify( CircuitComponent component )
	{
		var state = State();
		var root = component.GameObject.Root;
		var stamp = StampOf( root );

		if ( state.GroupVerified.TryGetValue( component, out var seen ) && seen == stamp )
		{
			state.GroupStable[component] = state.GroupStable.TryGetValue( component, out var stable ) ? stable + 1 : 1;
		}
		else
		{
			state.GroupVerified[component] = stamp;
			state.GroupStable[component] = 1;
		}

		var seenRoots = state.GroupScratch;
		seenRoots.Clear();
		foreach ( var wire in component.Wires )
		{
			if ( wire is null || !wire.IsLive ) continue;

			var source = wire.Source?.GameObject;
			if ( source is null ) continue;
			var sourceRoot = source.Root;
			if ( sourceRoot == root || seenRoots.Contains( sourceRoot ) ) continue;

			seenRoots.Add( sourceRoot );
			EnsureChecked( root, sourceRoot, state );
		}

		seenRoots.Clear();
	}

	/// <summary>
	/// Forgets a component's stamp (it detached, or its wires are gone).
	/// </summary>
	public static void Forget( CircuitComponent component )
	{
		var state = State();
		state.GroupVerified.Remove( component );
		state.GroupStable.Remove( component );
	}

	/// <summary>
	/// How many sweep visits a root has shown the same child and joint count (its "settled"
	/// count), for the component the stamp belongs to. The migration lane migrates at 2.
	/// </summary>
	public static int StableVisits( CircuitComponent component ) => State().GroupStable.TryGetValue( component, out var stable ) ? stable : 0;

	// The joint-count stamp of a root: its direct child count and the joint components in its
	// subtree, combined. A cheap change detector, not an identity.
	static int StampOf( GameObject root )
	{
		var children = 0;
		foreach ( var child in root.Children )
		{
			if ( child.IsValid() ) children++;
		}

		var joints = 0;
		foreach ( var joint in root.Components.GetAll<Joint>( FindMode.EverythingInSelf | FindMode.EverythingInDescendants ) )
		{
			if ( joint.IsValid() ) joints++;
		}

		return children * 1000003 + joints;
	}

	// The roots joined to <paramref name="root"/> by joints the Duplicator's walk would accept:
	// Object1/Object2 of the active joints its bodies and colliders list, and the two ends of the
	// active Joint components in its subtree (those are there a frame earlier than the physics
	// sets — Rigidbody.Joints fills once physics has made the joint). World, map and player roots
	// are left out, like LinkedGameObjectBuilder refuses them. Returns whether the neighbour cap
	// was hit (the caller then treats the roots as grouped).
	static bool Neighbours( GameObject root, HashSet<GameObject> into )
	{
		into.Clear();

		foreach ( var body in root.Components.GetAll<Rigidbody>( FindMode.EverythingInSelf | FindMode.EverythingInDescendants ) )
		{
			if ( !body.IsValid() || !body.Active ) continue;
			if ( AddJointEnds( body.Joints, root, into ) ) return true;
		}

		foreach ( var collider in root.Components.GetAll<Collider>( FindMode.EverythingInSelf | FindMode.EverythingInDescendants ) )
		{
			if ( !collider.IsValid() || !collider.Active ) continue;
			if ( AddJointEnds( collider.Joints, root, into ) ) return true;
		}

		foreach ( var joint in root.Components.GetAll<Joint>( FindMode.EverythingInSelf | FindMode.EverythingInDescendants ) )
		{
			if ( !joint.IsValid() || !joint.Active || joint.IsBroken ) continue;
			if ( AddNeighbour( joint.GameObject, root, into ) ) return true;
			if ( AddNeighbour( joint.Body, root, into ) ) return true;
		}

		return false;
	}

	static bool AddJointEnds( IReadOnlySet<Joint> joints, GameObject root, HashSet<GameObject> into )
	{
		if ( joints is null || joints.Count == 0 ) return false;

		foreach ( var joint in joints )
		{
			if ( joint is null || !joint.IsValid() || !joint.Active || joint.IsBroken ) continue;
			if ( AddNeighbour( joint.Object1, root, into ) ) return true;
			if ( AddNeighbour( joint.Object2, root, into ) ) return true;
		}

		return false;
	}

	// Adds the end's root; true when the cap was hit.
	static bool AddNeighbour( GameObject end, GameObject root, HashSet<GameObject> into )
	{
		if ( end is null || !end.IsValid() ) return false;
		if ( into.Count >= NeighbourCap ) return true;

		var other = end.Root;
		if ( other == root || !Acceptable( other ) ) return false;
		into.Add( other );
		return false;
	}

	// Whether the Duplicator's walk would take this root (its Add rules, minus the visited set).
	static bool Acceptable( GameObject root )
	{
		if ( !root.IsValid() || root.Tags.Has( "world" ) ) return false;
		if ( root.GetComponent<MapInstance>() is not null ) return false;
		if ( root.Components.Get<Player>( FindMode.EverythingInSelfAndDescendants ) is not null ) return false;
		return true;
	}

	static CircuitSystemState State() => CircuitSystem.State();
}
