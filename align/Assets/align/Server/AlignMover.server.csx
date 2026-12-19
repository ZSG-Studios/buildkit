/// <summary>
/// Host only. Moves objects for Align actions and records them for undo.
/// </summary>
public static class AlignMover
{
	/// <summary>
	/// The object an action moves when <paramref name="clicked"/> is hit: the networked object it is
	/// part of, or the clicked object itself.
	/// </summary>
	public static GameObject MovableRoot( GameObject clicked )
	{
		if ( !clicked.IsValid() ) return null;

		return clicked.Network.RootGameObject ?? clicked;
	}

	/// <summary>
	/// Sets <paramref name="target"/>'s world position and rotation (its scale is kept) and stops its
	/// physics body, so it stays where it was put.
	/// </summary>
	public static void Place( GameObject target, Transform world )
	{
		if ( !target.IsValid() ) return;

		target.WorldTransform = world.WithScale( target.WorldScale );

		var body = target.GetComponent<Rigidbody>();
		if ( body.IsValid() )
		{
			body.Velocity = Vector3.Zero;
			body.AngularVelocity = Vector3.Zero;
		}
	}

	/// <summary>
	/// Moves <paramref name="target"/> to <paramref name="world"/> and returns a new undo marker that
	/// puts it back. The player's oldest markers beyond the policy's limit are removed.
	/// </summary>
	public static AlignUndoMarker Move( Connection caller, GameObject target, Transform world )
	{
		var scene = target.Scene;
		var ownerId = caller is null ? Guid.Empty : caller.Id;
		Trim( scene, ownerId, AlignServerHost.Policy().MaxUndoMarkers - 1 );

		var go = new GameObject( scene, true, "align undo" );
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		go.NetworkMode = NetworkMode.Never;
		go.Tags.Add( "align_undo" );

		var marker = go.AddComponent<AlignUndoMarker>();
		marker.OwnerId = ownerId;
		marker.Age = 0;
		marker.Record( target, target.WorldTransform );

		Place( target, world );
		return marker;
	}

	/// <summary>
	/// Removes the undo markers of players who are no longer connected (their undo history went with
	/// them). Markers with no owner are left alone. A null or empty set is read as "unknown" (a game
	/// may hide <c>Connection.All</c>) and removes nothing. Returns how many were removed.
	/// </summary>
	public static int PruneDeparted( Scene scene, HashSet<Guid> connected )
	{
		if ( scene is null || connected is null || connected.Count == 0 ) return 0;

		var gone = scene.GetAll<AlignUndoMarker>()
			.Where( x => x.IsValid() && !x.GameObject.IsDestroyed && x.OwnerId != Guid.Empty && !connected.Contains( x.OwnerId ) )
			.ToList();

		foreach ( var marker in gone )
		{
			marker.GameObject.Destroy();
		}

		return gone.Count;
	}

	/// <summary>
	/// Removes the oldest undo markers of one player until at most <paramref name="keep"/> remain.
	/// </summary>
	public static void Trim( Scene scene, Guid ownerId, int keep )
	{
		if ( scene is null ) return;

		var mine = scene.GetAll<AlignUndoMarker>()
			.Where( x => x.IsValid() && !x.GameObject.IsDestroyed && x.OwnerId == ownerId )
			.OrderByDescending( x => (float)x.Age )
			.ToList();

		for ( int i = 0; i < mine.Count - Math.Max( keep, 0 ); i++ )
		{
			mine[i].GameObject.Destroy();
		}
	}
}
