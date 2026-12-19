/// <summary>
/// A big stack is one hidden undo bundle in its owner's undo history (one history update instead of
/// one per copy): undoing it removes every copy, undoing it mid-stack also stops the stack, and a bundle
/// whose copies are all gone removes itself. Each step's copies are reported to the host together.
/// </summary>
public static class StackUndoBatchTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var me = Connection.Local;
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "stack_test_tool" );
		var tool = holder.AddComponent<StackTool>( false );
		var listenerObject = new GameObject( true, "stack_test_listener" );
		var listener = listenerObject.AddComponent<StackTestListener>();
		var prop = StackFixture.Prop();
		var placed = new List<GameObject>();
		var bundles = new List<GameObject>();

		try
		{
			// The job reports each step's copies in one call.
			var steps = new List<int>();
			var direct = StackFixture.Job( prop, StackFixture.Request( 5 ), new StackJobEvents
			{
				Placed = ( List<GameObject> copies ) => steps.Add( copies.Count )
			} );
			direct.Step( 2 );
			direct.Step( 2 );
			direct.Step( 2 );
			placed.AddRange( direct.Copies() );
			check.Equal( "2,2,1", string.Join( ",", steps ), "one report per step, with that step's copies" );
			StackFixture.Destroy( direct.Copies() );

			// A big stack: its undo entry holds one bundle, which holds the copies.
			var count = StackTool.DirectUndoMax + 4;
			StackServerHost.Policy().SpawnsPerTick = 4;
			// Counts, not time: no copy-time limit (StackBudgetTests covers it).
			StackServerHost.Policy().CopyMsPerTick = 0;
			check.Equal( null, tool.Act( me, prop, StackFixture.Request( count ) ), "a big stack is queued" );
			var job = StackServerHost.State().For( me ).Active;
			check.True( job is not null, "the job is there" );
			if ( job is null ) return check.Result();
			for ( var i = 0; i < 10 && !job.Done; i++ ) StackServerHost.Tick();
			placed.AddRange( job.Copies() );
			check.True( job.Done, "the stack finished" );
			check.Equal( count, job.Copies().Count, "with every copy" );

			Player.RunUndo( me );
			check.Equal( "#stack.undo", listener.UndoName, "the undo entry is the stack's" );
			check.Equal( 1, listener.Undone?.Count ?? -1, "it holds one object, not one per copy" );
			var bundle = listener.Undone?.FirstOrDefault()?.GetComponent<StackUndoBundle>();
			check.True( bundle is not null, "the undo bundle" );
			if ( bundle is null ) return check.Result();
			bundles.Add( bundle.GameObject );
			check.True( (bundle.GameObject.Flags & GameObjectFlags.NotNetworked) != 0, "which is never networked" );
			check.Equal( count, bundle.Members.Count, "the bundle holds every copy" );
			check.True( job.Copies().All( x => bundle.Members.Contains( x ) ), "and only the copies" );

			listener.Hold = false;
			Player.RunUndo( me );
			check.True( job.Copies().All( x => !x.IsValid() || x.IsDestroyed ), "one undo removes every copy" );
			check.True( prop.IsValid() && !prop.IsDestroyed, "the original stays" );

			// Undoing a big stack while it is still placed removes what it placed and stops it.
			check.Equal( null, tool.Act( me, prop, StackFixture.Request( count ) ), "another big stack" );
			var second = StackServerHost.State().For( me ).Active;
			if ( second is null ) return check.Result();
			StackServerHost.Tick();
			placed.AddRange( second.Copies() );
			check.Equal( 4, second.Copies().Count, "it has placed four" );
			Player.RunUndo( me );
			check.True( second.Copies().All( x => !x.IsValid() || x.IsDestroyed ), "the undo removes them" );
			check.True( second.Step( 4 ), "and the stack stops" );
			check.Equal( 4, second.Copies().Count, "without placing more" );

			// A bundle whose copies are all gone removes itself, unless its stack is still running.
			var left = StackUndoBundle.Create( prop.Scene );
			var filling = StackUndoBundle.Create( prop.Scene );
			bundles.Add( left.GameObject );
			bundles.Add( filling.GameObject );
			filling.Filling = true;
			var member = StackFixture.Prop( StackFixture.Origin + Vector3.Up * 300, Rotation.Identity );
			placed.Add( member );
			left.Add( member );
			StackUndoBundle.Sweep( StackUndoBundle.SweepPerTick );
			check.True( !left.GameObject.IsDestroyed, "a bundle with a copy left stays" );
			StackFixture.Destroy( member );
			StackUndoBundle.Sweep( StackUndoBundle.SweepPerTick );
			check.True( left.GameObject.IsDestroyed, "a bundle with nothing left removes itself" );
			check.True( !filling.GameObject.IsDestroyed, "an empty bundle whose stack runs stays" );
		}
		finally
		{
			StackFixture.ResetHost();
			StackFixture.Destroy( placed );
			StackFixture.Destroy( bundles );
			StackFixture.Destroy( prop );
			holder.DestroyImmediate();
			listenerObject.DestroyImmediate();
		}

		return check.Result();
	}
}
