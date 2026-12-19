/// <summary>
/// Undo markers put moved objects back, only for their own undo, once, and old ones are trimmed.
/// </summary>
public static class AlignUndoTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var policy = AlignServerHost.Policy();
		var maxMarkers = policy.MaxUndoMarkers;
		try
		{
			var box = scene.Box( new Vector3( 5, 6, 7 ), Rotation.FromYaw( 20 ) );
			var start = box.WorldTransform;
			var moved = new Transform( new Vector3( 50, 60, 70 ), Rotation.FromPitch( 45 ) );

			var marker = AlignMover.Move( Connection.Local, box, moved );
			check.True( marker.IsValid(), "marker made" );
			check.Equal( 1, marker.Count, "records one object" );
			AlignTestAsserts.Same( check, moved, box.WorldTransform, "object moved" );
			check.True( marker.GameObject.Flags.HasFlag( GameObjectFlags.NotSaved ), "markers aren't saved" );
			check.True( marker.GameObject.Tags.Has( "align_undo" ), "markers are tagged" );

			// An undo of something else leaves it alone.
			var undo = AlignServerHost.Undo();
			check.Equal( 0, undo.Undone( new UndoEvent { Objects = new List<GameObject> { box } } ), "not this marker's undo" );
			check.True( !marker.Restored, "another entry's undo is ignored" );
			AlignTestAsserts.Same( check, moved, box.WorldTransform, "still moved" );

			// Its own undo puts the object back, once.
			check.Equal( 1, undo.Undone( new UndoEvent { Objects = new List<GameObject> { marker.GameObject } } ), "this marker's undo" );
			check.Equal( 0, undo.Undone( new UndoEvent { Objects = new List<GameObject> { marker.GameObject } } ), "a second undo restores nothing" );
			check.Equal( 0, undo.Undone( null ), "no event" );
			check.True( marker.Restored, "restored" );
			AlignTestAsserts.Same( check, start, box.WorldTransform, "back where it was" );

			box.WorldPosition = Vector3.Zero;
			marker.Restore();
			check.Near( Vector3.Zero, box.WorldPosition, 0.0001f, "restoring twice does nothing" );

			// A marker whose object is gone does nothing.
			var gone = scene.Box( Vector3.One );
			var goneMarker = AlignMover.Move( Connection.Local, gone, new Transform( Vector3.Up ) );
			gone.DestroyImmediate();
			goneMarker.Restore();
			check.True( goneMarker.Restored, "restoring with nothing left is fine" );

			// Old markers beyond the policy's count are trimmed, oldest first.
			scene.Clean();
			policy.MaxUndoMarkers = 3;
			var trimBox = scene.Box( Vector3.Zero );
			var first = AlignMover.Move( Connection.Local, trimBox, new Transform( Vector3.Up ) );
			for ( int i = 0; i < 3; i++ ) AlignMover.Move( Connection.Local, trimBox, new Transform( Vector3.Up * i ) );
			var live = Game.ActiveScene.GetAll<AlignUndoMarker>().Count( x => x.IsValid() && !x.GameObject.IsDestroyed );
			check.Equal( 3, live, "only the newest three are kept" );
			check.Equal( 3, AlignServerHost.Undo().CountOf( Connection.Local.Id ), "and only they are listed" );
			check.True( first.GameObject.IsDestroyed || !first.IsValid(), "the oldest went first" );

			// The single listener on the markers' root answers an undo for the marker it removed.
			var undoBox = scene.Box( new Vector3( 1, 2, 3 ) );
			var undoStart = undoBox.WorldTransform;
			var undoMarker = AlignMover.Move( Connection.Local, undoBox, new Transform( new Vector3( 9, 9, 9 ) ) );
			var listener = undoMarker.GameObject.Parent?.GetComponent<AlignUndoListener>();
			check.True( listener.IsValid(), "the markers' root carries the undo listener" );
			listener?.OnUndone( new UndoEvent { Objects = new List<GameObject> { trimBox, undoMarker.GameObject } } );
			check.True( undoMarker.Restored, "the listener restored the removed marker" );
			AlignTestAsserts.Same( check, undoStart, undoBox.WorldTransform, "and its object is back" );
			check.True( !first.IsValid() || !first.Restored, "a trimmed marker isn't restored" );
		}
		finally
		{
			policy.MaxUndoMarkers = maxMarkers;
			scene.Clean();
		}

		return check.Result();
	}
}
