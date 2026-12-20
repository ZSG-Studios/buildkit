/// <summary>
/// Individual marker removal and old-root destruction preserve a replacement owner's undo.
/// </summary>
public static class AlignSceneReleaseTests
{
	static AlignUndoMarker Add( GameObject root, Guid owner, GameObject target )
	{
		var go = new GameObject( root, true, "align_release_marker" );
		var marker = go.AddComponent<AlignUndoMarker>();
		marker.Record( target, target.WorldTransform );
		AlignServerHost.Undo().Add( marker, owner );
		return marker;
	}

	public static string Run()
	{
		var check = new AlignCheck();
		var index = AlignServerHost.Undo();
		var baseline = index.Count;
		var a = Guid.NewGuid();
		var b = Guid.NewGuid();
		var first = new Scene();
		Scene next = null;
		try
		{
			var oldRoot = index.Root( first );
			var target = new GameObject( first, true, "align_release_target" );
			var gone = Add( oldRoot, a, target ).Holder;
			var sibling = Add( oldRoot, b, target );
			var other = sibling.Holder;
			check.Equal( baseline + 2, index.Count, "both owners listed" );
			gone.DestroyImmediate();
			check.True( index.Find( gone ) is null, "independent removal drops lookup" );
			check.Equal( 0, index.QueueLengthOf( a ), "removed owner's queue released" );
			check.Equal( sibling, index.Find( other ), "other owner remains listed" );

			next = new Scene();
			var currentRoot = index.Root( next );
			var copy = new GameObject( next, true, "align_release_replacement" );
			var current = Add( currentRoot, a, copy );
			var holder = current.Holder;
			copy.WorldPosition = Vector3.Up * 50f;
			oldRoot.DestroyImmediate();
			index.ReleaseRoot( oldRoot );
			check.Equal( currentRoot, index.Root( next ), "late release keeps replacement root" );
			check.True( index.Find( other ) is null, "old lookup released" );
			check.Equal( 0, index.CountOf( b ), "old owner removed" );
			check.Equal( 0, index.QueueLengthOf( b ), "old owner queue released" );
			check.Equal( 1, index.CountOf( a ), "replacement owner remains" );
			check.Equal( current, index.Find( holder ), "replacement lookup remains" );

			currentRoot.DestroyImmediate();
			check.True( index.Find( holder ) is null, "replacement lookup released" );
			check.Equal( 0, index.CountOf( a ), "replacement owner released" );
			check.Equal( 0, index.QueueLengthOf( a ), "replacement queue released" );
			check.Equal( baseline, index.Count, "live count returns to baseline" );
			if ( baseline == 0 ) check.Equal( 0, index.QueueLength, "last removal releases dead entries immediately" );
			check.Near( Vector3.Up * 50f, copy.WorldPosition, 0.01f, "root release does not restore the target" );
		}
		finally
		{
			if ( next.IsValid() ) next.Destroy();
			first.Destroy();
		}

		return check.Result();
	}
}
