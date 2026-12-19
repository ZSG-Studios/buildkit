/// <summary>
/// One undo listener per scene, on the hidden root the bundles hang under: an undo costs one lookup per
/// object it removed, however many bundles the server holds. With 200 live bundles, a 500-object undo
/// that isn't Stack's makes 500 lookups and finds nothing; an undo of one bundle finds it.
/// </summary>
public static class StackUndoListenerTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var scene = Game.ActiveScene;
		var bundles = new List<StackUndoBundle>();
		var foreign = new List<GameObject>();
		var copies = new List<GameObject>();

		try
		{
			var indexed = StackUndoBundle.Indexed();
			for ( var i = 0; i < 200; i++ )
			{
				var bundle = StackUndoBundle.Create( scene );
				bundle.Filling = true;
				bundles.Add( bundle );
			}
			check.Equal( 200, StackUndoBundle.Indexed() - indexed, "200 bundles can be found by their object" );

			var root = StackUndoBundle.Root( scene );
			check.True( bundles.All( x => x.GameObject.Parent == root ), "every bundle hangs under the scene's undo root" );
			check.Equal( 1, root.Components.GetAll<StackUndoListener>( FindMode.EverythingInSelf ).Count(), "which carries the one listener" );
			check.True( bundles.All( x => x.GameObject.Components.Get<StackUndoListener>( FindMode.EverythingInSelf ) is null ), "bundles don't listen themselves" );
			check.Equal( 1, scene.GetAll<StackUndoListener>().Count(), "one listener in the scene" );
			check.True( (root.Flags & GameObjectFlags.NotNetworked) != 0 && (root.Flags & GameObjectFlags.NotSaved) != 0, "the root is never networked or saved" );

			for ( var i = 0; i < 500; i++ )
				foreign.Add( new GameObject( true, "stack_test_foreign" ) );

			var lookups = StackUndoBundle.Lookups();
			var found = StackUndoBundle.Undone( new UndoEvent { Objects = foreign } );
			var made = StackUndoBundle.Lookups() - lookups;
			check.Equal( 0, found, "an undo of other objects finds no bundle" );
			check.True( made <= 500, $"500 objects undone, {made} lookups (at most one each)" );

			// An undo of one bundle finds it, and its copies go.
			var target = bundles[7];
			var copy = StackFixture.Prop( StackFixture.Origin + Vector3.Up * 300, Rotation.Identity );
			copies.Add( copy );
			target.Add( copy );
			check.Equal( 1, StackUndoBundle.Undone( new UndoEvent { Objects = new List<GameObject> { target.GameObject } } ), "an undo of one bundle finds it" );
			check.True( !copy.IsValid() || copy.IsDestroyed, "and removes its copy" );
			check.Equal( 0, target.Members.Count, "leaving it empty" );

			// The lookup forgets a bundle once it is gone.
			var removed = bundles[3].GameObject;
			removed.DestroyImmediate();
			check.True( StackUndoBundle.Find( removed ) is null, "a removed bundle isn't found" );
		}
		finally
		{
			foreach ( var bundle in bundles )
				if ( bundle.IsValid() ) bundle.GameObject.DestroyImmediate();
			StackFixture.Destroy( foreign );
			StackFixture.Destroy( copies );
			StackFixture.ResetHost();
		}

		return check.Result();
	}
}
