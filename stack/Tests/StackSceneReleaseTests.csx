/// <summary>
/// Closing an old undo root releases even unswept bundles without touching a replacement.
/// </summary>
public static class StackSceneReleaseTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var watched = StackUndoBundle.Watched();
		var indexed = StackUndoBundle.Indexed();
		var first = new Scene();
		Scene next = null;
		try
		{
			var owner = Guid.NewGuid();
			var removed = StackUndoBundle.Create( first );
			var retained = StackUndoBundle.Create( first );
			removed.OwnerId = owner;
			retained.OwnerId = Guid.NewGuid();
			var oldRoot = StackUndoBundle.Root( first );
			var gone = removed.Holder;
			var sibling = retained.Holder;
			check.Equal( indexed + 2, StackUndoBundle.Indexed(), "both owners indexed" );
			gone.DestroyImmediate();
			check.True( StackUndoBundle.Find( gone ) is null, "individual removal unindexes the bundle" );
			check.Equal( retained, StackUndoBundle.Find( sibling ), "other owner stays indexed" );

			next = new Scene();
			var current = StackUndoBundle.Create( next );
			current.OwnerId = owner;
			var currentRoot = StackUndoBundle.Root( next );
			var holder = current.Holder;
			var copy = new GameObject( next, true, "stack_release_copy" );
			current.Add( copy );
			check.True( currentRoot != oldRoot, "replacement has a separate root" );

			// No runner tick between independent removal, root destruction and the count checks.
			oldRoot.DestroyImmediate();
			check.Equal( watched + 1, StackUndoBundle.Watched(), "no old bundles await a sweep" );
			check.Equal( indexed + 1, StackUndoBundle.Indexed(), "only the replacement was added" );
			check.True( StackUndoBundle.Find( sibling ) is null, "old sibling unindexed" );
			StackUndoBundle.ReleaseRoot( oldRoot );
			check.Equal( currentRoot, StackUndoBundle.Root( next ), "late release keeps replacement root" );
			check.Equal( current, StackUndoBundle.Find( holder ), "same owner in replacement stays indexed" );
			check.True( copy.IsValid() && current.Members.Contains( copy ), "replacement copy stays attached" );

			currentRoot.DestroyImmediate();
			check.Equal( indexed, StackUndoBundle.Indexed(), "index returns to baseline" );
			check.Equal( watched, StackUndoBundle.Watched(), "watch list returns to baseline" );
			check.True( copy.IsValid() && !copy.IsDestroyed, "root release does not undo the copy" );
		}
		finally
		{
			if ( next.IsValid() ) next.Destroy();
			first.Destroy();
		}

		return check.Result();
	}
}
