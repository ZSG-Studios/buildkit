/// <summary>
/// The host forgets players who left: their state goes and their running stack stops, keeping what it
/// placed. Connected players are kept.
/// </summary>
public static class StackPruneTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var me = Connection.Local;
		var prop = StackFixture.Prop();
		var state = StackServerHost.State();
		StackJob job = null;

		try
		{
			// The state itself, against an explicit set of connected ids.
			var kept = Guid.NewGuid();
			var gone = Guid.NewGuid();
			state.Players[kept] = new StackPlayerState();
			var departed = new StackPlayerState();
			job = StackFixture.Job( prop, StackFixture.Request( 3 ) );
			job.Step( 1 );
			departed.Active = job;
			state.Players[gone] = departed;
			state.Queue.Add( job );

			check.Equal( 1, state.Prune( new HashSet<Guid> { kept } ), "one player forgotten" );
			check.True( state.Players.ContainsKey( kept ), "the connected player is kept" );
			check.True( !state.Players.ContainsKey( gone ), "the departed player is forgotten" );
			check.True( job.Done, "their stack is stopped" );
			check.Equal( 1, job.Copies().Count, "keeping what it placed" );
			check.True( job.Copies()[0].IsValid(), "which is still there" );

			// The host prunes against who is really connected, and drops the stopped stack from the queue.
			state.Players.Clear();
			state.For( me );
			state.Players[gone] = new StackPlayerState();
			check.True( Connection.All.Any( c => c.Id == me.Id ), "the local connection is connected" );
			check.Equal( 1, StackServerHost.PruneDeparted(), "the departed player is pruned" );
			check.True( state.Players.ContainsKey( me.Id ), "the local player is kept" );
			StackServerHost.Tick();
			check.Equal( 0, state.Queue.Count, "a stopped stack leaves the queue" );

			// Starting a stack prunes too.
			state.Players[gone] = new StackPlayerState();
			var started = StackServerHost.Begin( me, prop, StackFixture.Request( 1 ), null, out var refusal );
			check.True( started is not null, $"a stack starts ({refusal?.Reason})" );
			check.True( !state.Players.ContainsKey( gone ), "and forgets players who left" );
		}
		finally
		{
			foreach ( var queued in state.Queue.ToList() ) StackFixture.Destroy( queued.Copies() );
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
