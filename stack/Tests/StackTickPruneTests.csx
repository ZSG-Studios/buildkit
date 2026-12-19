/// <summary>
/// The tick forgets players who left at most once every <c>PruneEvery</c> seconds, not every fixed
/// update, and still forgets them.
/// </summary>
public static class StackTickPruneTests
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
			StackServerHost.Policy().SpawnsPerTick = 1;
			job = StackFixture.Job( prop, new StackRequest { Count = 20, Freeze = true } );
			state.Queue.Add( job );
			state.For( me ).Active = job;
			var gone = Guid.NewGuid();

			var now = 1000f;
			state.Players[gone] = new StackPlayerState();
			StackServerHost.Tick( now );
			check.True( !state.Players.ContainsKey( gone ), "the first tick forgets a departed player" );
			check.Near( now, state.LastPrune, 0.001f, "and remembers when" );

			state.Players[gone] = new StackPlayerState();
			StackServerHost.Tick( now + 0.5f );
			check.True( state.Players.ContainsKey( gone ), "half a second later the tick doesn't prune" );
			check.Equal( 2, job.Copies().Count, "but still places copies" );

			StackServerHost.Tick( now + StackServerHost.PruneEvery + 0.01f );
			check.True( !state.Players.ContainsKey( gone ), "a second later it prunes again" );
			check.True( state.Players.ContainsKey( me.Id ), "the connected player is kept" );
			check.True( !job.Done, "and their stack keeps going" );

			state.Players[gone] = new StackPlayerState();
			StackServerHost.Tick( now - 10f );
			check.True( !state.Players.ContainsKey( gone ), "a clock that went back prunes too" );
		}
		finally
		{
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
