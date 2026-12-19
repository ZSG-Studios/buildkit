/// <summary>
/// The tool's owner → host RPC runs the whole action chain on the host: the tool action fires, the
/// request is clamped and queued through the host hook, each copy is owned by the caller and goes
/// into one undo entry, and when the stack ends its copies are tracked and the post tool action fires
/// with them. A cancelled or refused action queues nothing and posts nothing.
/// </summary>
public static class StackToolActionTests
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

		try
		{
			StackServerHost.Policy().SpawnsPerTick = 2;
			// Counts, not time: no copy-time limit (StackBudgetTests covers it).
			StackServerHost.Policy().CopyMsPerTick = 0;
			var counted = new List<int>();
			StackServerHost.State().CountCopies = ( Connection owner, List<GameObject> copies ) => counted.Add( copies.Count );

			// The RPC clamps what the client sent: unknown direction and space, a NaN offset.
			tool.Stack( prop, 3, 99, 7, new Vector3( float.NaN, 0, 0 ), Angles.Zero, false,
				true, (int)StackWeld.Chain, true, true, true, true );
			check.Equal( 1, listener.Started, "the tool action fired" );
			var job = StackServerHost.State().For( me ).Active;
			check.True( job is not null, "the RPC queued a stack" );
			if ( job is null ) return check.Result();

			check.Equal( 3, job.Request.Count, "count" );
			check.Equal( StackDirection.Up, job.Request.Layout.Direction, "an unknown direction becomes up" );
			check.Equal( StackSpace.Prop, job.Request.Layout.Space, "an unknown space becomes prop" );
			check.Near( Vector3.Zero, job.Request.Layout.Offset, 0.0001f, "a NaN offset becomes zero" );
			check.Equal( StackWeld.Chain, job.Request.Weld, "weld chain" );
			check.True( job.Request.Freeze && job.Request.NoCollide, "options carried" );
			check.Equal( 3, tool.Pending, "the tool shows the whole stack pending" );
			check.Equal( 3, tool.PendingTotal, "and its size" );
			check.Equal( "0/3", tool.Status?.Primary, "the status shows the progress" );

			StackServerHost.Tick();
			check.Equal( 1, tool.Pending, "each copy updates what is left" );
			check.Equal( "2/3", tool.Status?.Primary, "and the progress" );
			check.Equal( 0, listener.Posted, "no post action before the stack ends" );
			check.Equal( "2", string.Join( ",", counted ), "the first tick's copies count toward Sandbox's limits at once" );
			StackServerHost.Tick();
			placed.AddRange( job.Copies() );

			check.True( job.Done, "the stack finished" );
			check.Equal( 0, tool.Pending, "nothing pending once done" );
			check.Equal( 0, tool.PendingTotal, "no stack size once done" );
			check.True( tool.Status is null, "no status once done" );
			check.Equal( 1, listener.Posted, "one post tool action" );
			check.Equal( "2,1", string.Join( ",", counted ), "each tick's copies are counted once, nothing again at the end" );
			check.Equal( 3, listener.Created?.Count ?? -1, "it reports the three copies as created" );
			check.True( listener.Created is not null && listener.Created.All( x => placed.Contains( x ) ), "the created objects are the copies" );

			foreach ( var copy in placed )
			{
				check.True( copy.GetComponent<Ownable>()?.Owner == me, "a copy is owned by the caller" );
				foreach ( var constraint in copy.Children.Where( x => x.Tags.Has( "constraint" ) ) )
					check.True( constraint.GetComponent<Ownable>()?.Owner == me, "its constraints are owned by the caller" );
			}

			// The whole stack is one undo entry (the listener holds the undo back and records it).
			Player.RunUndo( me );
			check.Equal( "#stack.undo", listener.UndoName, "the undo entry is the stack's" );
			check.Equal( 3, listener.Undone?.Count ?? -1, "one undo covers every copy" );
			check.True( listener.Undone is not null && placed.All( x => listener.Undone.Contains( x ) ), "the undo holds the copies" );

			// A listener cancels the action: nothing is queued and there is no line of our own.
			listener.Cancel = true;
			var cancelled = tool.Act( me, prop, StackFixture.Request( 1 ) );
			listener.Cancel = false;
			check.True( cancelled is not null && cancelled.Reason is null, "a cancelled action is a quiet refusal" );
			check.True( !StackServerHost.State().For( me ).IsBusy(), "a cancelled action queues nothing" );

			// The host side isn't there (a client): refused as unavailable.
			var hooks = StackHost.Hooks();
			var start = hooks.Start;
			hooks.Start = null;
			try
			{
				check.Equal( "stack.refuse.unavailable", tool.Act( me, prop, StackFixture.Request( 1 ) )?.Reason, "no host hook" );
			}
			finally
			{
				hooks.Start = start;
			}
			check.Equal( "stack.refuse.unavailable", tool.Act( me, prop, null )?.Reason, "no request" );

			// The host refuses: nothing pending, nothing posted.
			StackServerHost.Policy().MaxPerStack = 2;
			check.Equal( "stack.refuse.limit", tool.Act( me, prop, StackFixture.Request( 3 ) )?.Reason, "the hook's refusal comes back" );
			check.Equal( 0, tool.Pending, "a refused stack isn't pending" );
			StackServerHost.Policy().MaxPerStack = 50;
			var plain = new GameObject( true, "stack_test_plain" );
			check.Equal( "stack.refuse.not_prop", tool.Act( me, plain, StackFixture.Request( 1 ) )?.Reason, "not a prop" );
			plain.DestroyImmediate();
			check.Equal( 1, listener.Posted, "refused actions post nothing" );
		}
		finally
		{
			StackFixture.ResetHost();
			StackFixture.Destroy( placed );
			StackFixture.Destroy( prop );
			holder.DestroyImmediate();
			listenerObject.DestroyImmediate();
		}

		return check.Result();
	}
}
