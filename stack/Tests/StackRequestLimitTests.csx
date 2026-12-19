/// <summary>
/// A flood of stack requests stays cheap for the host: every request (refused ones too) counts toward
/// the per-second request limit, checked before anything else; the per-minute stack rate is checked
/// before the totals that may walk every copy; and near the server total, many requests in one tick
/// walk the copies once.
/// </summary>
public static class StackRequestLimitTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var me = Connection.Local;
		var prop = StackFixture.Prop();
		var state = StackServerHost.State();
		var policy = StackServerHost.Policy();
		StackJob job = null;

		try
		{
			// The window itself.
			var times = new List<float>();
			check.True( StackRate.TryRequest( times, 10f, 2 ), "first request" );
			check.True( StackRate.TryRequest( times, 10.5f, 2 ), "second request" );
			check.True( !StackRate.TryRequest( times, 10.9f, 2 ), "third in the second is refused" );
			check.Equal( 2, times.Count, "a refused request isn't recorded" );
			check.True( StackRate.TryRequest( times, 11f, 2 ), "allowed once the first is a second old" );
			check.True( StackRate.TryRequest( new List<float> { 500f }, 10f, 1 ), "times from a later clock are dropped" );
			check.True( StackRate.TryRequest( times, 11f, 0 ), "0 means no limit" );

			// Refused requests count: the limit holds even when every request is refused anyway.
			policy.MaxRequestsPerSecond = 3;
			policy.MaxPerStack = 2;
			var reasons = new List<string>();
			for ( var i = 0; i < 5; i++ )
			{
				StackServerHost.Begin( me, prop, StackFixture.Request( 3 ), null, out var refused );
				reasons.Add( refused?.Reason );
			}
			check.Equal( "stack.refuse.limit", reasons[2], "the first three get the real reason" );
			check.Equal( "stack.refuse.requests", reasons[3], "the fourth in the second is refused as too many" );
			check.Equal( "stack.refuse.requests", reasons[4], "and so is the fifth" );
			StackServerHost.Begin( me, prop, StackFixture.Request( 3 ), null, out var named );
			check.Equal( "3", named?.Tokens?["max"], "the refusal names the limit" );
			check.Equal( 3, state.For( me ).Requests.Count, "only the requests let through are on record" );

			policy.MaxRequestsPerSecond = 0;
			StackServerHost.Begin( me, prop, StackFixture.Request( 3 ), null, out var lifted );
			check.Equal( "stack.refuse.limit", lifted?.Reason, "0 lifts the request limit" );
			policy.Reset();
			check.Equal( 10, policy.MaxRequestsPerSecond, "Reset puts the request limit back" );

			// Near the server total: the per-minute rate is checked before anything walks the copies.
			policy.MaxTotalPropsServer = 3;
			job = StackServerHost.Begin( me, prop, new StackRequest { Count = 3, Freeze = true }, null, out var refusal );
			check.True( job is not null, $"a stack of 3 starts ({refusal?.Reason})" );
			if ( job is null ) return check.Result();
			StackFixture.Run( job );
			state.Queue.Clear();
			check.Equal( 3, state.Tracked, "the server is at its total" );

			var player = state.For( me );
			var now = Time.Now + 5f;
			policy.MaxStacksPerMinute = 1;
			var walks = state.Walks;
			check.Equal( "stack.refuse.rate", StackServerHost.Check( me, prop, StackFixture.Request( 1 ), now )?.Reason, "past the stack rate, the rate refuses first" );
			check.Equal( walks, state.Walks, "and nothing walked the copies" );

			// Many refused requests in one tick walk the copies once.
			policy.MaxStacksPerMinute = 0;
			walks = state.Walks;
			for ( var i = 0; i < 100; i++ )
			{
				if ( StackServerHost.Check( me, prop, StackFixture.Request( 1 ), now )?.Reason != "stack.refuse.server_total" )
				{
					check.True( false, "every request is refused at the server total" );
					break;
				}
			}
			check.Equal( walks + 1, state.Walks, "100 refused requests in one tick walk the copies once" );

			// The next tick walks again and sees removed copies.
			StackFixture.Destroy( job.Copies()[0] );
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 1 ), now + 0.02f )?.Reason, "a later tick sees the removed copy" );
			check.Equal( walks + 2, state.Walks, "by walking again" );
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
