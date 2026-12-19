/// <summary>
/// The policy's server-wide total of stacked copies: every player's copies count, also of players who
/// left, and so do copies queued stacks have still to place; undone copies free room; 0 lifts it.
/// </summary>
public static class StackServerTotalTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var me = Connection.Local;
		var prop = StackFixture.Prop();
		var other = StackFixture.Prop( StackFixture.Origin + new Vector3( 300, 0, 0 ), Rotation.Identity );
		var state = StackServerHost.State();
		var policy = StackServerHost.Policy();
		StackJob job = null;
		StackJob queued = null;

		try
		{
			check.True( StackServerHost.FitsServerTotal( 1000000 ), "no server total by default" );

			policy.MaxTotalPropsServer = 4;
			job = StackServerHost.Begin( me, prop, new StackRequest { Count = 3, Freeze = true }, null, out var refusal );
			check.True( job is not null, $"a stack of 3 starts ({refusal?.Reason})" );
			StackFixture.Run( job );
			state.Queue.Clear();
			check.Equal( 3, state.Tracked, "its copies are counted for the server" );

			var over = StackServerHost.Check( me, prop, StackFixture.Request( 2 ), Time.Now + 1f );
			check.Equal( "stack.refuse.server_total", over?.Reason, "3 + 2 is past the server total" );
			check.Equal( "4", over?.Tokens?["max"], "the refusal names the total" );
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 1 ), Time.Now + 2f )?.Reason, "3 + 1 fits" );

			// Another player's copies count, and still count after they leave.
			var someone = Guid.NewGuid();
			state.Players[someone] = new StackPlayerState();
			state.AddCopy( state.Players[someone], other );
			check.Equal( "stack.refuse.server_total", StackServerHost.Check( me, prop, StackFixture.Request( 1 ), Time.Now + 3f )?.Reason, "another player's copy counts" );
			check.Equal( 1, state.Prune( new HashSet<Guid> { me.Id } ), "they leave" );
			check.Equal( 1, state.Departed().Count, "their copy is kept for the count" );
			check.Equal( "stack.refuse.server_total", StackServerHost.Check( me, prop, StackFixture.Request( 1 ), Time.Now + 4f )?.Reason, "a departed player's copy still counts" );
			// Removing a copy frees room: the running count is corrected when it says the limit is near
			// (each check here is a later tick, since one tick walks the copies at most once).
			// Removing a copy frees room: the running count is corrected when it says the limit is near.
			StackFixture.Destroy( other );
			check.Equal( 4, state.Tracked, "the running count hasn't seen it yet" );
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 1 ), Time.Now + 5f )?.Reason, "the removed copy frees room" );
			check.Equal( 3, state.Tracked, "and the running count is corrected" );
			check.Equal( 0, state.Departed().Count, "gone copies of departed players are dropped" );

			// Copies a queued stack has still to place count too.
			queued = StackServerHost.Begin( me, prop, new StackRequest { Count = 1, Freeze = true }, null, out refusal );
			check.True( queued is not null, $"a stack of 1 is queued ({refusal?.Reason})" );
			check.True( !StackServerHost.FitsServerTotal( 1 ), "3 placed + 1 queued + 1 is past 4" );
			check.True( StackServerHost.FitsServerTotal( 0 ), "3 placed + 1 queued fits" );

			policy.MaxTotalPropsServer = 0;
			check.True( StackServerHost.FitsServerTotal( 1000000 ), "0 lifts the server total" );
		}
		finally
		{
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			if ( queued is not null ) StackFixture.Destroy( queued.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( prop );
			StackFixture.Destroy( other );
		}

		return check.Result();
	}
}
