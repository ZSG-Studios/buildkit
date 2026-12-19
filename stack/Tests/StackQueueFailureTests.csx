/// <summary>
/// A stack that throws while it is placed is stopped and dropped, keeping what it placed, and the other
/// stacks in the queue carry on.
/// </summary>
public static class StackQueueFailureTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var prop = StackFixture.Prop();
		var state = StackServerHost.State();
		StackJob bad = null;
		StackJob good = null;

		try
		{
			StackServerHost.Policy().SpawnsPerTick = 1;
			bad = StackFixture.Job( prop, StackFixture.Request( 3 ), new StackJobEvents
			{
				Spawned = ( GameObject copy, int left ) => { throw new InvalidOperationException( "stack test failure" ); }
			} );
			good = StackFixture.Job( prop, StackFixture.Request( 2 ) );
			state.Queue.Add( bad );
			state.Queue.Add( good );

			StackServerHost.Tick();
			check.True( bad.Done, "the failing stack is stopped" );
			check.Equal( 1, bad.Copies().Count, "keeping the copy it placed" );
			check.True( !state.Queue.Contains( bad ), "and leaves the queue" );
			check.Equal( 1, good.Copies().Count, "the other stack still placed its copy this tick" );

			StackServerHost.Tick();
			check.True( good.Done, "and finishes" );
			check.Equal( 0, state.Queue.Count, "the queue is empty" );
		}
		finally
		{
			if ( bad is not null ) StackFixture.Destroy( bad.Copies() );
			if ( good is not null ) StackFixture.Destroy( good.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
