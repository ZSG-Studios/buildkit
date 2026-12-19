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
	/// puts it back. The player's oldest markers beyond <see cref="AlignPolicy.MaxUndoMarkers"/>, and
	/// the server's oldest beyond <see cref="AlignPolicy.MaxUndoMarkersTotal"/>, are removed first.
	/// </summary>
	public static AlignUndoMarker Move( Connection caller, GameObject target, Transform world )
	{
		return Move( caller is null ? Guid.Empty : caller.Id, target, world );
	}

	/// <summary>
	/// <see cref="Move(Connection, GameObject, Transform)"/> for the player with connection id
	/// <paramref name="ownerId"/> (<see cref="Guid.Empty"/> for no player). Costs the same however many
	/// markers the server holds: trimming pops the oldest from the lists in <see cref="AlignServerHost.Undo"/>.
	/// </summary>
	public static AlignUndoMarker Move( Guid ownerId, GameObject target, Transform world )
	{
		var scene = target.Scene;
		var policy = AlignServerHost.Policy();
		var index = AlignServerHost.Undo();
		index.Trim( ownerId, Math.Max( policy.MaxUndoMarkers, 1 ) - 1 );
		if ( policy.MaxUndoMarkersTotal > 0 ) index.TrimTotal( policy.MaxUndoMarkersTotal - 1 );

		var go = new GameObject( index.Root( scene ), true, "align undo" );
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		go.NetworkMode = NetworkMode.Never;
		go.Tags.Add( "align_undo" );

		var marker = go.AddComponent<AlignUndoMarker>();
		marker.Age = 0;
		marker.Record( target, target.WorldTransform );
		index.Add( marker, ownerId );

		Place( target, world );
		return marker;
	}

	/// <summary>
	/// Removes the undo markers of players who are no longer connected (their undo history went with
	/// them). Markers with no owner are left alone. A null or empty set is read as "unknown" (a game
	/// may hide <c>Connection.All</c>) and removes nothing. Walks the players with markers, not the
	/// scene. Returns how many were removed.
	/// </summary>
	public static int PruneDeparted( Scene scene, HashSet<Guid> connected )
	{
		return AlignServerHost.Undo().PruneDeparted( scene, connected );
	}

	/// <summary>
	/// Removes the oldest undo markers of one player until at most <paramref name="keep"/> remain.
	/// Returns how many were removed.
	/// </summary>
	public static int Trim( Scene scene, Guid ownerId, int keep )
	{
		if ( scene is null ) return 0;

		return AlignServerHost.Undo().Trim( ownerId, keep );
	}
}
