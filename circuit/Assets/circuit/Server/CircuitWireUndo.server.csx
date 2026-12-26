//
// Host only. Undo of Circuit wires without a networked object per wire.
//

/// <summary>
/// One wire a <see cref="CircuitWireUndoToken"/> remembers: the component and input it feeds, and
/// where it came from. Undo removes only a wire that is still exactly this one, so a wire that was
/// replaced, unwired or pruned meanwhile is left alone.
/// </summary>
public sealed class CircuitWireRecord
{
	/// <summary>
	/// The component the wire feeds.
	/// </summary>
	public CircuitComponent Target { get; set; }

	/// <summary>
	/// The input id on the target.
	/// </summary>
	public string Input { get; set; }

	/// <summary>
	/// The component whose output drives the wire.
	/// </summary>
	public CircuitComponent Source { get; set; }

	/// <summary>
	/// The source's output id.
	/// </summary>
	public string Output { get; set; }

	/// <summary>Transient identity distinguishes re-routes between the same ports.</summary>
	public CircuitWire Wire { get; set; }
	public CircuitWire Previous { get; set; }
	/// <summary>The Constant this wire turned secret, if it did.</summary>
	public CircuitConstant MadeSecret { get; set; }
	public int AppliedCombine { get; set; }
	public CircuitWire Promoted { get; set; }
	// Only an explicit live edit restores across targets. Batch undo stays input-local.
	public CircuitComponent PreviousTarget { get; set; }
	public List<CircuitWire> PriorSiblings { get; set; }
	public string AppliedKey { get; set; }
	public string PreviousKey { get; set; }
	// Batch links are initially paint-only. Preserve later cable edits even
	// when they leave the wire instance and both endpoints unchanged.
	public bool Batch { get; set; }
	public CircuitRoute AppliedRoute { get; set; }
	public int AppliedPaint { get; set; }
}

/// <summary>
/// The undo entry for a wiring click: one hidden, unsaved, unnetworked object (never sent to a
/// client, never in a save or a copy) under the scene's hidden <c>circuit undo</c> root, holding
/// every wire the click made. Sandbox's undo destroys the object — and Circuit learns of that only
/// through the one <see cref="Global.IUndoEvents"/> listener on the <see cref="CircuitTickRunner"/>
/// (<see cref="CircuitWireUndo.Undone"/>), which takes the wires off their targets. The token's own
/// <see cref="OnDestroy"/> does no wire work: pruning, trimming and scene teardown destroy tokens
/// freely and their wires stay.
/// </summary>
public sealed class CircuitWireUndoToken : Component
{
	/// <summary>
	/// The wires this click made, in the order they were made.
	/// </summary>
	public readonly List<CircuitWireRecord> Records = new();

	/// <summary>
	/// The player the token is for (set by <see cref="CircuitWireUndo"/>).
	/// </summary>
	public Guid OwnerId { get; set; }

	/// <summary>
	/// The click group this token is for: one click's wires share it.
	/// </summary>
	public int Group { get; set; }

	/// <summary>
	/// Whether the token's undo already ran (the wires are off).
	/// </summary>
	public bool Undone { get; set; }

	/// <summary>
	/// Whether every wire this token remembers is gone (replaced, unwired, pruned). Such a token
	/// is destroyed by the budgeted sweep.
	/// </summary>
	public bool AllDead
	{
		get
		{
			// Asked for up to 256 tokens every tick, so the record that was live last time is asked first: a token
			// with many dead records in front of a live one doesn't walk past them each time.
			if ( liveAt < Records.Count && CircuitWireUndo.RecordIsLive( Records[liveAt] ) ) return false;
			// No foreach: each one allocates in a script.
			for ( var i = 0; i < Records.Count; i++ )
			{
				if ( !CircuitWireUndo.RecordIsLive( Records[i] ) ) continue;
				liveAt = i;
				return false;
			}

			return true;
		}
	}

	// Where AllDead found a live record last.
	int liveAt;

	/// <summary>
	/// Remembers one wire.
	/// </summary>
	public void Record( CircuitComponent target, string input, CircuitComponent source, string output )
	{
		foreach ( var wire in target.Wires )
		{
			if ( wire is null || wire.Source != source || !string.Equals( wire.Input, input, StringComparison.OrdinalIgnoreCase ) ||
				!string.Equals( wire.Output, output, StringComparison.OrdinalIgnoreCase ) ) continue;
			Remember( target, wire );
			return;
		}
	}

	/// <summary>Keep the instance just added without another search through the inputs.</summary>
	public void Remember( CircuitComponent target, CircuitWire wire )
	{
		Records.Add( new CircuitWireRecord { Target = target, Input = wire.Input, Source = wire.Source as CircuitComponent, Output = wire.Output, Wire = wire, AppliedCombine = wire.Combine } );
	}

	// Only downgrade the exact original singleton. A later member must keep its mode.
	static bool RestoreSingle( CircuitWireRecord record )
	{
		var prior = record.Promoted;
		if ( prior is null || prior.Combine != record.AppliedCombine || !record.Target.Wires.Contains( prior ) ) return false;
		foreach ( var other in record.Target.Wires )
			if ( other is not null && other != prior && other != record.Wire &&
				string.Equals( other.Input, record.Input, StringComparison.OrdinalIgnoreCase ) ) return false;
		return true;
	}

	/// <summary>
	/// Takes every remembered wire off its target that is still exactly that wire. Returns how
	/// many went. Doesn't evaluate anything: the caller flushes once at the end.
	/// </summary>
	public int RemoveWires()
	{
		if ( Undone ) return 0;

		Undone = true;
		// A grouped undo must not change any still-live wire if one affected endpoint was revoked.
		var caller = Connection.Find( OwnerId );
		foreach ( var record in Records )
		{
			if ( record.AppliedKey is not null || !CircuitWireUndo.RecordIsLive( record ) ) continue;
			if ( !CircuitWiring.CanRemove( caller, record.Target, record.Wire ) ||
				(record.Promoted is not null && record.Target.Wires.Contains( record.Promoted ) &&
					!CircuitWiring.CanRemove( caller, record.Target, record.Promoted, true )) ||
				// A replaced wire whose source is gone can't come back, so it mustn't hold up the undo.
				(record.Previous?.Source is CircuitComponent replaced && replaced.IsValid() &&
					!CircuitWiring.CanRemove( caller, record.Target, record.Previous )) ) return 0;
		}
		var removed = 0;
		for ( var i = Records.Count - 1; i >= 0; i-- )
		{
			var record = Records[i];
			if ( !CircuitWireUndo.RecordIsLive( record ) ) continue;
			if ( record.AppliedKey is not null )
			{
				if ( CircuitWiring.UndoRewire( record, caller ) ) removed++;
				continue;
			}
			if ( RestoreSingle( record ) ) record.Promoted.Combine = 0;
			CircuitWiring.RemoveWire( record.Target, record.Wire );
			CircuitPinSecret.Unwired( record.MadeSecret );
			var old = record.Previous;
			if ( old is not null && old.Source is CircuitComponent source && source.IsValid() && caller is not null &&
				OwnableExtensions.HasAccess( source.GameObject, caller ) && OwnableExtensions.HasAccess( record.Target.GameObject, caller ) &&
				CircuitWiring.Check( source, old.Output, record.Target, old.Input ) is null )
			{
				record.Target.Wires.Add( old );
				record.Target.WireRevision++;
				CircuitSystem.Listen( source, record.Target );
				CircuitSystem.Recount( record.Target );
				if ( old.Route?.Custom == true ) CircuitWiring.SyncPaths( record.Target );
				CircuitSystem.RefreshInput( record.Target, old.Input );
				CircuitSystem.MarkDirty( record.Target );
				CircuitGrouping.Ensure( source.GameObject.Root, record.Target.GameObject.Root );
			}
			removed++;
		}

		Records.Clear();
		return removed;
	}

	// Bookkeeping only: the index learns the token is gone. Never touches wires (see the class doc).
	protected override void OnDestroy()
	{
		CircuitWireUndo.Forget( this );
		base.OnDestroy();
	}
}

/// <summary>
/// Every live <see cref="CircuitWireUndoToken"/>, kept under one hidden <c>circuit undo</c> root
/// per scene: a lookup from each token's object (for the undo listener), each player's tokens in
/// the order they were made (for trimming to <see cref="CircuitPolicySettings.MaxWireUndosPerPlayer"/>)
/// and the player's newest token per click group (so the wires of one click group undo together).
/// The sweep destroys tokens whose wires are all dead, a few per tick; a player who left has their
/// tokens destroyed, their wires staying.
/// </summary>
public sealed class CircuitWireUndo
{
	readonly Dictionary<GameObject, CircuitWireUndoToken> byObject = new();
	readonly Queue<CircuitWireUndoToken> all = new();
	readonly Dictionary<Guid, Queue<CircuitWireUndoToken>> byOwner = new();
	readonly Dictionary<Guid, Dictionary<int, CircuitWireUndoToken>> latestByOwnerGroup = new();
	readonly Queue<Guid> owners = new();
	readonly Queue<Guid> departed = new();
	int ownersLeft;
	GameObject root;

	/// <summary>
	/// How many tokens are listed, server-wide.
	/// </summary>
	public int Count => all.Count;

	/// <summary>
	/// How many tokens <paramref name="owner"/> has.
	/// </summary>
	public int CountOf( Guid owner ) => byOwner.TryGetValue( owner, out var queue ) ? queue.Count : 0;

	/// <summary>
	/// How many token objects the by-object map holds: one per listed token (a token leaves when it
	/// is destroyed or its undo ran). Read-only, so tests outside the class can count the map.
	/// </summary>
	public int TrackedObjects => byObject.Count;

	/// <summary>
	/// Owners waiting for another turn. Each turn checks for a reconnect first.
	/// </summary>
	public int DepartedCount => departed.Count;

	/// <summary>Continue the current pass between periodic connection checks.</summary>
	public bool PrunePending => ownersLeft > 0 || departed.Count > 0;

	/// <summary>Mark a pass due even when this step must skip the removal lane.</summary>
	public void SchedulePrune()
	{
		if ( !PrunePending ) ownersLeft = owners.Count;
	}

	/// <summary>
	/// Whether <paramref name="go"/> is a listed token's object.
	/// </summary>
	public bool Knows( GameObject go ) => go is not null && byObject.ContainsKey( go );

	/// <summary>
	/// The hidden root every token in <paramref name="scene"/> hangs under. Made on first use, and
	/// again if it was removed or the scene changed.
	/// </summary>
	public GameObject Root( Scene scene )
	{
		if ( root.IsValid() && !root.IsDestroyed && root.Scene == scene ) return root;

		// Once per scene (or after scripts reload): adopt a root already there rather than add another.
		foreach ( var child in scene.Children )
		{
			if ( !child.IsValid() || child.IsDestroyed || !child.Tags.Has( "circuit_undo" ) ) continue;
			root = child;
			return root;
		}

		root = new GameObject( scene, true, "circuit undo" );
		root.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		root.NetworkMode = NetworkMode.Never;
		root.Tags.Add( "circuit_undo" );
		return root;
	}

	/// <summary>
	/// The caller's newest live token for this click group, if there is one: valid, not destroyed,
	/// not undone. One click group undoes together through one token.
	/// </summary>
	public CircuitWireUndoToken TokenFor( Guid owner, int group )
	{
		if ( !latestByOwnerGroup.TryGetValue( owner, out var groups ) || !groups.TryGetValue( group, out var token ) ) return null;
		if ( !token.IsValid() || token.GameObject is null || token.GameObject.IsDestroyed || token.Undone )
		{
			groups.Remove( group );
			return null;
		}

		return token;
	}

	/// <summary>
	/// Makes a new token for <paramref name="owner"/>'s click group under the scene's undo root,
	/// lists it (trimming the player's oldest past the cap) and remembers it as the group's token.
	/// </summary>
	public CircuitWireUndoToken Make( Scene scene, Guid owner, int group )
	{
		var go = new GameObject( Root( scene ), false, "circuit_wire_undo" );
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		go.Enabled = true;

		var token = go.AddComponent<CircuitWireUndoToken>();
		token.OwnerId = owner;
		token.Group = group;

		if ( !byOwner.TryGetValue( owner, out var queue ) )
		{
			queue = new Queue<CircuitWireUndoToken>();
			byOwner[owner] = queue;
			owners.Enqueue( owner );
		}

		queue.Enqueue( token );
		all.Enqueue( token );
		byObject[go] = token;

		if ( !latestByOwnerGroup.TryGetValue( owner, out var groups ) )
		{
			groups = new Dictionary<int, CircuitWireUndoToken>();
			latestByOwnerGroup[owner] = groups;
		}

		groups[group] = token;

		Trim( owner, CircuitPolicy.Current().MaxWireUndosPerPlayer );
		return token;
	}

	/// <summary>
	/// Removes <paramref name="owner"/>'s oldest tokens past <paramref name="keep"/>. A trimmed
	/// token's wires stay: only the undo entry goes.
	/// </summary>
	public int Trim( Guid owner, int keep )
	{
		if ( !byOwner.TryGetValue( owner, out var queue ) ) return 0;

		var removed = 0;
		while ( queue.Count > Math.Max( 0, keep ) )
		{
			var token = queue.Dequeue();
			if ( !token.IsValid() ) continue;

			Kill( token );
			removed++;
		}

		return removed;
	}

	/// <summary>
	/// The undo ran and <paramref name="go"/> was one of the objects it removed: take the token's
	/// wires off their targets. One lookup per undone object, however many tokens exist. Returns
	/// how many tokens undid wires.
	/// </summary>
	public int Undone( UndoEvent e )
	{
		var objects = e?.Objects;
		if ( objects is null || byObject.Count == 0 ) return 0;

		var touched = 0;
		for ( var i = 0; i < objects.Count; i++ )
		{
			var go = objects[i];
			if ( go is null || !byObject.TryGetValue( go, out var token ) ) continue;

			byObject.Remove( go );
			if ( !token.IsValid() || token.Undone ) continue;

			touched += token.RemoveWires();
		}

		if ( touched > 0 ) CircuitSystem.Flush();
		return touched;
	}

	/// <summary>
	/// A token went away (undone, trimmed, its scene closing): unlist it. Safe to call twice.
	/// </summary>
	public static void Forget( CircuitWireUndoToken token )
	{
		if ( token is null ) return;

		CircuitSystem.State().UndoTokens.Unlist( token );
	}

	void Unlist( CircuitWireUndoToken token )
	{
		var go = token.GameObject;
		if ( go is not null && byObject.TryGetValue( go, out var listed ) && listed == token ) byObject.Remove( go );

		if ( token.OwnerId != Guid.Empty && byOwner.TryGetValue( token.OwnerId, out var queue ) )
		{
			// Lazy: the dead entry is skipped when it reaches the front (Trim and the sweep drain it).
			if ( queue.Count > 0 && queue.Peek() == token ) queue.Dequeue();
		}

		if ( all.Count > 0 && all.Peek() == token ) all.Dequeue();

		if ( latestByOwnerGroup.TryGetValue( token.OwnerId, out var groups ) && groups.TryGetValue( token.Group, out var latest ) && latest == token )
		{
			groups.Remove( token.Group );
		}
	}

	/// <summary>
	/// How many tokens one <see cref="Sweep"/> rotates (dequeues, and re-enqueues while their wires
	/// live), whatever the token count: 256, one player's full default cap
	/// (CircuitPolicySettings.MaxWireUndosPerPlayer). Each visit walks the token's records and each
	/// record does a linear <c>WireInto</c> on its target, so uncapped the walk grew with every
	/// token on the server (64 players at the cap is 16,384 tokens a step). Capped, a step visits
	/// 256 tokens at most, and with a full visit budget the whole set gets its turn every 64
	/// steps (about a second at 64 tick). A busy removal lane can delay a dead token's
	/// turn (its wires are already gone, so nothing else changes). Tokens past the cap keep their
	/// place in the rotation.
	/// </summary>
	public const int SweepVisits = 256;

	/// <summary>
	/// Destroys up to <paramref name="max"/> tokens whose wires are all dead (the wires were
	/// replaced, unwired or pruned some other way), visiting at most <see cref="SweepVisits"/>
	/// tokens a call — the rest get a later step's turn, so the walk's cost is bounded whatever
	/// the token count. Called a slice per tick from <see cref="CircuitSystem.Step"/>. Returns how
	/// many were destroyed.
	/// </summary>
	public int Sweep( int max, bool metered = false )
	{
		var removed = 0;
		var visits = Math.Min( SweepVisits, all.Count );
		while ( all.Count > 0 && removed < max && visits-- > 0 )
		{
			var token = all.Dequeue();
			if ( !token.IsValid() || token.GameObject.IsDestroyed || token.Undone ) continue;
			if ( !token.AllDead )
			{
				all.Enqueue( token );
				continue;
			}

			if ( !metered ) Kill( token );
			else if ( !TryKill( token ) )
			{
				all.Enqueue( token );
				break;
			}
			removed++;
		}

		return removed;
	}

	// Tokens are standalone, hidden leaves. Reserve before unlinking a live token.
	bool TryKill( CircuitWireUndoToken token )
	{
		var removal = CircuitRemoval.Queue();
		var budget = CircuitSystem.State().Removal;
		if ( !removal.TryBeginImmediate( budget, CircuitPolicy.Current().RemoveObjectsPerTick, 1 ) ) return false;
		var start = CircuitClock.Now();
		try { Kill( token ); }
		finally { removal.EndImmediate( budget, CircuitClock.Now() - start ); }
		return true;
	}

	/// <summary>Combined owner discovery and token visits, including stale entries.</summary>
	public const int PruneVisits = 256;

	/// <summary>
	/// Rotate one token per departed owner, retaining the next turn on budget refusal.
	/// Each owner is in exactly one queue. Never inspect or disconnect the saved wires.
	/// </summary>
	public int PruneDeparted( Scene scene, HashSet<Guid> connected )
	{
		if ( scene is null ) return 0;

		SchedulePrune();
		var visits = 0;
		while ( ownersLeft > 0 && visits < PruneVisits / 2 )
		{
			ownersLeft--;
			visits++;
			var owner = owners.Dequeue();
			if ( owner == Guid.Empty || (connected is not null && connected.Contains( owner )) ) owners.Enqueue( owner );
			else departed.Enqueue( owner );
		}

		var removed = 0;
		while ( departed.Count > 0 && visits++ < PruneVisits )
		{
			var owner = departed.Peek();
			if ( connected is not null && connected.Contains( owner ) )
			{
				owners.Enqueue( departed.Dequeue() );
				continue;
			}

			var queue = byOwner[owner];
			if ( queue.Count > 0 )
			{
				var token = queue.Peek();
				if ( !token.IsValid() || token.GameObject.IsDestroyed || token.Undone ) queue.Dequeue();
				else if ( token.Scene != scene )
				{
					owners.Enqueue( departed.Dequeue() );
					continue;
				}
				else
				{
					// Unlist dequeues this exact head only after the reservation succeeds.
					if ( !TryKill( token ) ) break;
					removed++;
				}
			}

			departed.Dequeue();
			if ( queue.Count > 0 ) departed.Enqueue( owner );
			else
			{
				byOwner.Remove( owner );
				latestByOwnerGroup.Remove( owner );
			}
		}
		return removed;
	}

	// Destroys a token and unlists it. Its wires stay.
	void Kill( CircuitWireUndoToken token )
	{
		Unlist( token );
		if ( token.IsValid() && token.GameObject.IsValid() && !token.GameObject.IsDestroyed ) token.GameObject.Destroy();
	}

	/// <summary>
	/// Unlists and destroys every token (and the root), for tests and scene teardown. Wires stay.
	/// </summary>
	public void Clear()
	{
		while ( all.Count > 0 )
		{
			var token = all.Dequeue();
			if ( token.IsValid() && token.GameObject.IsValid() && !token.GameObject.IsDestroyed ) token.GameObject.DestroyImmediate();
		}

		byObject.Clear();
		byOwner.Clear();
		owners.Clear();
		departed.Clear();
		ownersLeft = 0;
		latestByOwnerGroup.Clear();
		if ( root.IsValid() ) root.DestroyImmediate();
		root = null;
	}

	/// <summary>
	/// Whether a record still names exactly the wire it was made for.
	/// </summary>
	public static bool RecordIsLive( CircuitWireRecord record )
	{
		var target = record?.Target;
		if ( !target.IsValid() ) return false;

		var wire = record.Wire;
		if ( wire is null || !target.Wires.Contains( wire ) || wire.Source != record.Source ||
			!string.Equals( wire.Input, record.Input, StringComparison.OrdinalIgnoreCase ) ) return false;
		if ( (record.Batch || record.AppliedKey is not null) && wire.Combine != record.AppliedCombine ) return false;
		if ( record.AppliedKey is not null && wire.Route != record.AppliedRoute ) return false;
		if ( record.Batch && (wire.Route != record.AppliedRoute || wire.Route?.Custom == true ||
			(wire.Route?.Paint ?? 0) != record.AppliedPaint || (wire.Route?.Width ?? 0.2f) != 0.2f) ) return false;
		return string.Equals( wire.Output, record.Output, StringComparison.OrdinalIgnoreCase );
	}
}
