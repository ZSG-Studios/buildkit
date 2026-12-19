/// <summary>
/// A stack whose tool goes away while it is being placed stops, keeps what it placed, and its end
/// doesn't touch the removed tool: no undo, no tracking and no post tool action. The copies placed
/// so far were counted toward the owner's Sandbox limits by the host as they were placed.
/// </summary>
public static class StackToolGoneTests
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
		StackJob job = null;

		try
		{
			Connection countedFor = null;
			var counted = new List<GameObject>();
			StackServerHost.State().CountCopies = ( Connection owner, List<GameObject> copies ) =>
			{
				countedFor = owner;
				counted.AddRange( copies );
			};

			check.Equal( null, tool.Act( me, prop, StackFixture.Request( 3 ) ), "the stack is queued" );
			job = StackServerHost.State().For( me ).Active;
			check.True( job is not null, "the job is there" );
			if ( job is null ) return check.Result();

			job.Step( 1 );
			check.Equal( 1, job.Copies().Count, "one copy placed" );

			holder.DestroyImmediate();

			// Stepped directly, so anything the end of the stack throws fails this test.
			check.True( job.Step( 1 ), "the stack stops once its tool is gone" );
			check.Equal( 1, job.Copies().Count, "it places nothing more" );
			check.True( job.Copies()[0].IsValid(), "and keeps what it placed" );
			check.Equal( 0, listener.Posted, "no post tool action from a removed tool" );
			check.True( countedFor == me, "the host counts the copies toward the owner's Sandbox limits itself" );
			check.Equal( 1, counted.Count, "every copy placed" );
			check.True( counted.Count == 1 && counted[0] == job.Copies()[0], "and only those" );
		}
		finally
		{
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( prop );
			if ( holder.IsValid() ) holder.DestroyImmediate();
			listenerObject.DestroyImmediate();
		}

		return check.Result();
	}
}
