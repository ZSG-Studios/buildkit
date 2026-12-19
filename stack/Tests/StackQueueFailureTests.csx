/// <summary>
/// A stack that throws while it is placed is stopped and dropped, keeping what it placed, and the other
/// stacks in the queue carry on, even when the stack's end throws as well.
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
		StackJob worse = null;
		StackJob after = null;

		try
		{
			StackServerHost.Policy().SpawnsPerTick = 1;
			// Counts, not time: no copy-time limit (StackBudgetTests covers it).
			StackServerHost.Policy().CopyMsPerTick = 0;
			bad = StackFixture.Job( prop, StackFixture.Request( 3 ), new StackJobEvents
			{
				Spawned = ( GameObject copy, int left ) => { throw new InvalidOperationException( "stack test failure" ); }
			} );
			good = StackFixture.Job( prop, StackFixture.Request( 2 ) );
			// Two players' stacks: one player's broken stack doesn't take the other's turn.
			good.OwnerId = Guid.NewGuid();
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

			// A stack whose end throws too (a broken tool) is still dropped, and the others still run.
			worse = StackFixture.Job( prop, StackFixture.Request( 3 ), new StackJobEvents
			{
				Spawned = ( GameObject copy, int left ) => { throw new InvalidOperationException( "stack test failure" ); },
				Finished = ( List<GameObject> copies ) => { throw new InvalidOperationException( "stack test finish failure" ); }
			} );
			after = StackFixture.Job( prop, StackFixture.Request( 1 ) );
			after.OwnerId = Guid.NewGuid();
			state.Queue.Add( worse );
			state.Queue.Add( after );

			StackServerHost.Tick();
			check.True( worse.Done, "a stack whose end throws is still stopped" );
			check.True( !state.Queue.Contains( worse ), "and leaves the queue" );
			check.True( after.Done && after.Copies().Count == 1, "the stack after it still ran this tick" );

			// Stopping directly never throws either.
			var stopped = StackFixture.Job( prop, StackFixture.Request( 1 ), new StackJobEvents
			{
				Finished = ( List<GameObject> copies ) => { throw new InvalidOperationException( "stack test finish failure" ); }
			} );
			stopped.Stop();
			check.True( stopped.Done, "a stop whose end throws still ends the job" );
		}
		finally
		{
			if ( bad is not null ) StackFixture.Destroy( bad.Copies() );
			if ( good is not null ) StackFixture.Destroy( good.Copies() );
			if ( worse is not null ) StackFixture.Destroy( worse.Copies() );
			if ( after is not null ) StackFixture.Destroy( after.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
