/// <summary>
/// The tool's own undo grouping: a paste of several roots puts one host-only bundle in the undo history
/// (one entry, one history update), so a single undo removes the whole paste (also the roots still
/// waiting in the queue, mid-paste) and nothing else, and each paste is its own entry. A single-root paste
/// puts the root itself in. Bundles whose roots are gone remove themselves, a budget of roots per sweep.
/// </summary>
public static class BlueprintUndoTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 13 );
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "blueprint_test_undo_tool" );
		var tool = holder.AddComponent<BlueprintTool>( false );
		var listenerObject = new GameObject( true, "blueprint_test_undo_listener" );
		var listener = listenerObject.AddComponent<BlueprintTestUndoListener>();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			var c = world.Prop( new Vector3( 120f, 0f, 0f ) );
			world.Weld( a, b );
			world.Link( b, c );
			check.Equal( null, world.Copy( a ), "the contraption copies" );
			check.Equal( 3, world.LastCount, "with its three roots" );

			// The first paste comes in whole.
			tool.RequestPaste( default, 0f, true, true, true );
			var first = BlueprintCallers.For( world.Caller ).Job;
			check.True( first is not null, "the first paste is queued" );
			if ( first is null ) return check.Result();
			first.RunToEnd();
			world.Track( first.Roots );
			check.True( first.Roots.All( x => x.IsValid() && !x.IsDestroyed ), "the first paste is in" );
			var bundle = Game.ActiveScene.GetAllComponents<BlueprintUndoBundle>().FirstOrDefault( x => !x.GameObject.IsDestroyed && x.Members.Contains( first.Roots[0] ) );
			check.True( bundle is not null, "the paste's undo is a bundle" );
			check.True( bundle is not null && bundle.Members.Count == 3 && first.Roots.All( x => bundle.Members.Contains( x ) ), "holding exactly its three roots" );
			check.True( bundle is not null && !bundle.GameObject.Network.Active && bundle.GameObject.NetworkMode == NetworkMode.Never, "never networked" );

			// The second is undone a third of the way in.
			tool.RequestPaste( default, 0f, true, true, true );
			var second = BlueprintCallers.For( world.Caller ).Job;
			check.True( second is not null && second != first, "the second paste is queued" );
			if ( second is null || second == first ) return check.Result();
			check.Equal( null, second.Prepare(), "the second paste is read" );
			world.Track( second.Roots );
			check.True( !second.Step( 1 ), "one root of the second paste is in" );

			Player.RunUndo( world.Caller );
			check.Equal( 1, listener.Undone, "one undo ran" );
			check.Equal( "#blueprint.undo.paste", listener.LastName, "it is the paste's entry" );
			check.Equal( 1, listener.LastCount, "one entry holds one object for the whole paste: its bundle" );
			check.True( second.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "one undo removes the whole second paste" );
			check.True( first.Roots.All( x => x.IsValid() && !x.IsDestroyed ), "the first paste is its own entry and stays" );
			check.True( new[] { a, b, c }.All( x => x.IsValid() && !x.IsDestroyed ), "the copied originals stay" );

			second.RunToEnd();
			check.True( second.IsDone && second.IsCancelled, "the undone paste ends cancelled" );
			check.Equal( 1, listener.Undone, "nothing more was undone" );

			Player.RunUndo( world.Caller );
			check.Equal( 2, listener.Undone, "the next undo ran" );
			check.Equal( 1, listener.LastCount, "the first paste is one bundle too" );
			check.True( first.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "the first paste is gone" );
			check.True( new[] { a, b, c }.All( x => x.IsValid() && !x.IsDestroyed ), "the copied originals still stay" );

			// Sweeping: a bundle whose roots are gone removes itself, and a sweep checks at most its budget.
			var members = new List<GameObject>();
			for ( var i = 0; i < 10; i++ ) members.Add( new GameObject( true, "blueprint_test_bundle_member" ) );
			var swept = BlueprintUndoBundle.Create( Game.ActiveScene, members );
			check.Equal( 10, swept.Members.Count, "a bundle holds what it was given" );
			check.True( BlueprintUndoBundle.Sweep( 4 ) <= 4, "a sweep checks at most its budget" );
			check.True( swept.IsValid() && !swept.GameObject.IsDestroyed, "a bundle with its roots stays" );
			foreach ( var member in members ) member.DestroyImmediate();
			var sweeps = 0;
			while ( swept.IsValid() && !swept.GameObject.IsDestroyed && sweeps++ < 100 ) BlueprintUndoBundle.Sweep( 4 );
			check.True( !swept.IsValid() || swept.GameObject.IsDestroyed, "a bundle whose roots are gone removes itself" );
			check.True( sweeps >= 3, "over several budgeted sweeps (" + sweeps + ")" );

			// One listener for every bundle, and an undo finds the bundles it removed by lookup.
			var many = new List<BlueprintUndoBundle>();
			var roots = new List<GameObject>();
			for ( var i = 0; i < 50; i++ )
			{
				var root = new GameObject( true, "blueprint_test_bundle_member" );
				roots.Add( root );
				many.Add( BlueprintUndoBundle.Create( Game.ActiveScene, new[] { root } ) );
			}

			check.Equal( 1, Game.ActiveScene.GetAllComponents<BlueprintUndoListener>().Count( x => !x.GameObject.IsDestroyed ), "fifty bundles share one undo listener" );
			check.True( many.All( x => x.GameObject.Parent == BlueprintUndoBundle.Root( Game.ActiveScene ) ), "hanging under the scene's hidden undo root" );
			check.True( many.All( x => BlueprintUndoBundle.Find( x.GameObject ) == x ), "each bundle is found by its object" );
			check.Equal( 0, BlueprintUndoBundle.Undone( new UndoEvent { Objects = new List<GameObject> { roots[0] } } ), "an undo of other objects finds no bundle" );
			check.Equal( 1, BlueprintUndoBundle.Undone( new UndoEvent { Objects = new List<GameObject> { many[7].GameObject } } ), "an undo of one bundle finds it" );
			check.True( !roots[7].IsValid() || roots[7].IsDestroyed, "and removes its root" );
			var others = new List<GameObject>( roots );
			others.RemoveAt( 7 );
			check.True( others.All( x => x.IsValid() && !x.IsDestroyed ), "and no other bundle's" );

			var indexed = BlueprintUndoBundle.Indexed();
			many[3].GameObject.DestroyImmediate();
			check.Equal( indexed - 1, BlueprintUndoBundle.Indexed(), "a removed bundle leaves the lookup" );
			foreach ( var root in roots )
			{
				if ( root.IsValid() ) root.DestroyImmediate();
			}

			foreach ( var each in many )
			{
				if ( each.IsValid() ) each.GameObject.DestroyImmediate();
			}
		}
		finally
		{
			holder.DestroyImmediate();
			listenerObject.DestroyImmediate();
			world.Clean();
		}

		return check.Result();
	}
}
