/// <summary>
/// The tool's own undo grouping: every root of one paste goes into one shared undo entry, so a single
/// undo removes the whole paste (also the roots still waiting in the queue, mid-paste) and nothing
/// else, and each paste is its own entry.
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
			world.Track( first.Roots );
			first.RunToEnd();
			check.True( first.Roots.All( x => x.IsValid() && !x.IsDestroyed ), "the first paste is in" );

			// The second is undone a third of the way in.
			tool.RequestPaste( default, 0f, true, true, true );
			var second = BlueprintCallers.For( world.Caller ).Job;
			check.True( second is not null && second != first, "the second paste is queued" );
			if ( second is null || second == first ) return check.Result();
			world.Track( second.Roots );
			check.True( !second.Step( 1 ), "one root of the second paste is in" );

			Player.RunUndo( world.Caller );
			check.Equal( 1, listener.Undone, "one undo ran" );
			check.Equal( "#blueprint.undo.paste", listener.LastName, "it is the paste's entry" );
			check.Equal( 3, listener.LastCount, "one entry holds every root of the paste, also those still queued" );
			check.True( second.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "one undo removes the whole second paste" );
			check.True( first.Roots.All( x => x.IsValid() && !x.IsDestroyed ), "the first paste is its own entry and stays" );
			check.True( new[] { a, b, c }.All( x => x.IsValid() && !x.IsDestroyed ), "the copied originals stay" );

			second.RunToEnd();
			check.True( second.IsDone && second.IsCancelled, "the undone paste ends cancelled" );
			check.Equal( 3, listener.LastCount, "nothing was brought in after the undo" );

			Player.RunUndo( world.Caller );
			check.Equal( 2, listener.Undone, "the next undo ran" );
			check.Equal( 3, listener.LastCount, "it removes the first paste's three roots in one entry" );
			check.True( first.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "the first paste is gone" );
			check.True( new[] { a, b, c }.All( x => x.IsValid() && !x.IsDestroyed ), "the copied originals still stay" );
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
