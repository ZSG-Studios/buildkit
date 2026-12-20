/// <summary>
/// Host only. Every live <see cref="AlignUndoMarker"/>, kept in the order they were made: per player
/// and server-wide, plus a lookup from each marker's object. Trimming the oldest, forgetting players
/// who left and answering an undo touch only the markers concerned, never a scan of the scene, so the
/// cost of a move doesn't grow with the number of players or markers on the server.
/// All markers hang under one hidden, unsaved, unnetworked root object per scene, which carries the
/// single <see cref="AlignUndoListener"/> that hears Sandbox's undos.
/// The queues are first-in first-out with lazy removal (scripts can't use <c>LinkedList</c>): a
/// marker removed out of order (undone, pruned) stays in its queues as a dead entry, skipped when it
/// reaches the front, and a queue is rebuilt once its dead entries outnumber its live ones.
/// </summary>
public sealed class AlignUndoIndex
{
	/// <summary>
	/// Dead entries a queue may hold beyond its live count before it is rebuilt.
	/// </summary>
	public const int CompactSlack = 32;

	readonly Dictionary<Guid, Queue<AlignUndoMarker>> byOwner = new();
	readonly Dictionary<Guid, int> liveByOwner = new();
	readonly Queue<AlignUndoMarker> all = new();
	readonly Dictionary<GameObject, AlignUndoMarker> byObject = new();
	readonly List<Guid> departed = new();
	int live;
	GameObject root;

	/// <summary>
	/// A previous scene can close after its replacement has created a root.
	/// </summary>
	public void ReleaseRoot( GameObject closing )
	{
		if ( (object)root == (object)closing ) root = null;
	}

	/// <summary>
	/// How many markers are listed, server-wide.
	/// </summary>
	public int Count => live;

	/// <summary>
	/// How many players have markers listed.
	/// </summary>
	public int Owners => liveByOwner.Count;

	/// <summary>
	/// How many entries the server-wide queue holds, dead ones included (at most about twice
	/// <see cref="Count"/> plus <see cref="CompactSlack"/>).
	/// </summary>
	public int QueueLength => all.Count;

	/// <summary>
	/// How many markers <paramref name="owner"/> has listed.
	/// </summary>
	public int CountOf( Guid owner ) => liveByOwner.TryGetValue( owner, out var count ) ? count : 0;

	/// <summary>
	/// How many entries <paramref name="owner"/>'s queue holds, dead ones included.
	/// </summary>
	public int QueueLengthOf( Guid owner ) => byOwner.TryGetValue( owner, out var queue ) ? queue.Count : 0;

	/// <summary>
	/// The oldest listed marker server-wide, or null. Drops dead entries from the front.
	/// </summary>
	public AlignUndoMarker Oldest()
	{
		while ( all.Count > 0 && !all.Peek().Listed ) all.Dequeue();

		return all.Count > 0 ? all.Peek() : null;
	}

	/// <summary>
	/// The listed marker whose object is <paramref name="go"/>, or null.
	/// </summary>
	public AlignUndoMarker Find( GameObject go )
	{
		if ( go is null ) return null;

		return byObject.TryGetValue( go, out var marker ) ? marker : null;
	}

	/// <summary>
	/// The hidden object every marker in <paramref name="scene"/> hangs under, with the undo listener
	/// on it. Made on first use, and again if it was removed or the scene changed.
	/// </summary>
	public GameObject Root( Scene scene )
	{
		if ( root.IsValid() && !root.IsDestroyed && root.Scene == scene ) return root;

		// Once per scene (or after scripts reload): adopt a root already there rather than add another.
		foreach ( var child in scene.Children )
		{
			if ( !child.IsValid() || child.IsDestroyed || !child.Tags.Has( "align_undo" ) ) continue;
			if ( child.GetComponent<AlignUndoListener>() is null ) continue;

			root = child;
			return root;
		}

		root = new GameObject( scene, true, "align undo" );
		root.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		root.NetworkMode = NetworkMode.Never;
		root.Tags.Add( "align_undo" );
		root.AddComponent<AlignUndoListener>();
		return root;
	}

	/// <summary>
	/// Lists <paramref name="marker"/> as the newest of <paramref name="owner"/> and of the server.
	/// A marker already listed is left as it is.
	/// </summary>
	public void Add( AlignUndoMarker marker, Guid owner )
	{
		if ( !marker.IsValid() || marker.Listed ) return;

		if ( !byOwner.TryGetValue( owner, out var queue ) )
		{
			queue = new Queue<AlignUndoMarker>();
			byOwner[owner] = queue;
		}

		marker.OwnerId = owner;
		marker.Holder = marker.GameObject;
		marker.Listed = true;
		queue.Enqueue( marker );
		all.Enqueue( marker );
		byObject[marker.Holder] = marker;
		liveByOwner[owner] = CountOf( owner ) + 1;
		live++;
	}

	/// <summary>
	/// Removes <paramref name="owner"/>'s oldest markers until at most <paramref name="keep"/> remain.
	/// Costs one step per marker removed (plus dead entries passed). Returns how many were removed.
	/// </summary>
	public int Trim( Guid owner, int keep )
	{
		if ( !byOwner.TryGetValue( owner, out var queue ) ) return 0;

		var removed = 0;
		var limit = Math.Max( keep, 0 );
		while ( CountOf( owner ) > limit && queue.Count > 0 )
		{
			var marker = queue.Dequeue();
			if ( !marker.Listed ) continue;

			Evict( marker );
			removed++;
		}

		return removed;
	}

	/// <summary>
	/// Removes the oldest markers server-wide, whoever made them, until at most <paramref name="keep"/>
	/// remain. Costs one step per marker removed (plus dead entries passed). Returns how many were removed.
	/// </summary>
	public int TrimTotal( int keep )
	{
		var removed = 0;
		var limit = Math.Max( keep, 0 );
		while ( live > limit && all.Count > 0 )
		{
			var marker = all.Dequeue();
			if ( !marker.Listed ) continue;

			Evict( marker );
			removed++;
		}

		return removed;
	}

	/// <summary>
	/// Removes the markers in <paramref name="scene"/> of every player not in <paramref name="connected"/>
	/// (markers with no owner stay). Walks the players with markers, not the scene. A null or empty set
	/// removes nothing. Returns how many were removed.
	/// </summary>
	public int PruneDeparted( Scene scene, HashSet<Guid> connected )
	{
		if ( scene is null || connected is null || connected.Count == 0 ) return 0;

		departed.Clear();
		foreach ( var owner in byOwner.Keys )
		{
			if ( owner != Guid.Empty && !connected.Contains( owner ) ) departed.Add( owner );
		}

		var removed = 0;
		foreach ( var owner in departed )
		{
			if ( !byOwner.TryGetValue( owner, out var queue ) ) continue;

			var entries = queue.Count;
			for ( int i = 0; i < entries && queue.Count > 0; i++ )
			{
				var marker = queue.Dequeue();
				if ( !marker.Listed ) continue;

				if ( marker.IsValid() && marker.Scene != scene )
				{
					queue.Enqueue( marker );
					continue;
				}

				Evict( marker );
				removed++;
			}
		}

		departed.Clear();
		return removed;
	}

	/// <summary>
	/// An undo has run: puts back the objects of every listed marker it removed. One dictionary
	/// lookup per removed object, however many markers exist. Returns how many markers restored.
	/// </summary>
	public int Undone( UndoEvent e )
	{
		var objects = e?.Objects;
		if ( objects is null || byObject.Count == 0 ) return 0;

		var restored = 0;
		for ( int i = 0; i < objects.Count; i++ )
		{
			var go = objects[i];
			if ( go is null || !byObject.TryGetValue( go, out var marker ) ) continue;
			if ( !marker.IsValid() || marker.Restored ) continue;

			marker.Restore();
			restored++;
		}

		return restored;
	}

	/// <summary>
	/// Unlists <paramref name="marker"/> (it was removed: undone, trimmed, or its scene closed). Safe to
	/// call more than once. Its queue entries go when they reach the front or the queue is rebuilt.
	/// </summary>
	public void Forget( AlignUndoMarker marker )
	{
		if ( marker is null || !marker.Listed ) return;

		marker.Listed = false;
		live--;

		var owner = marker.OwnerId;
		var left = CountOf( owner ) - 1;
		if ( left <= 0 )
		{
			liveByOwner.Remove( owner );
			byOwner.Remove( owner );
		}
		else
		{
			liveByOwner[owner] = left;
			if ( byOwner.TryGetValue( owner, out var queue ) && queue.Count > left * 2 + CompactSlack ) byOwner[owner] = Compact( queue );
		}

		if ( live == 0 ) all.Clear();
		else if ( all.Count > live * 2 + CompactSlack )
		{
			var kept = Compact( all );
			all.Clear();
			foreach ( var m in kept ) all.Enqueue( m );
		}

		var holder = marker.Holder;
		if ( holder is not null && byObject.TryGetValue( holder, out var found ) && found == marker ) byObject.Remove( holder );

		marker.Holder = null;
	}

	/// <summary>
	/// Removes every listed marker and the root object at once, and forgets them. For tests and a host
	/// game's reset only, never a runtime path: no request or tick calls it. It destroys at most
	/// <see cref="AlignPolicy.MaxUndoMarkersTotal"/> (4096 by default) hidden, unnetworked markers
	/// with <c>DestroyImmediate</c>, so nothing is sent to clients and nothing is left for the next frame.
	/// </summary>
	public void Clear()
	{
		while ( all.Count > 0 )
		{
			var marker = all.Dequeue();
			if ( !marker.Listed ) continue;

			Forget( marker );
			if ( marker.IsValid() && marker.GameObject.IsValid() ) marker.GameObject.DestroyImmediate();
		}

		byOwner.Clear();
		liveByOwner.Clear();
		byObject.Clear();
		live = 0;
		if ( root.IsValid() ) root.DestroyImmediate();
		root = null;
	}

	static Queue<AlignUndoMarker> Compact( Queue<AlignUndoMarker> queue )
	{
		var kept = new Queue<AlignUndoMarker>();
		foreach ( var marker in queue )
		{
			if ( marker.Listed ) kept.Enqueue( marker );
		}

		return kept;
	}

	void Evict( AlignUndoMarker marker )
	{
		Forget( marker );
		if ( marker.IsValid() && marker.GameObject.IsValid() && !marker.GameObject.IsDestroyed ) marker.GameObject.Destroy();
	}
}
