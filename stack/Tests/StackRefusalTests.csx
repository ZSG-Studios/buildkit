/// <summary>
/// The host refuses stacks that break the rules or the policy, with the right reason and tokens.
/// </summary>
public static class StackRefusalTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var me = Connection.Local;
		var prop = StackFixture.Prop();
		var plain = new GameObject( true, "stack_test_plain" );
		var extras = new List<GameObject>();
		var policy = StackServerHost.Policy();
		var now = 1000f;

		try
		{
			check.Equal( "stack.refuse.unavailable", StackServerHost.Check( null, prop, StackFixture.Request( 1 ), now )?.Reason, "no caller" );
			check.Equal( "stack.refuse.unavailable", StackServerHost.Check( me, prop, null, now )?.Reason, "no request" );
			check.Equal( "stack.refuse.no_target", StackServerHost.Check( me, null, StackFixture.Request( 1 ), now )?.Reason, "no target" );
			check.Equal( "stack.refuse.not_prop", StackServerHost.Check( me, plain, StackFixture.Request( 1 ), now )?.Reason, "not a prop" );
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 3 ), now ), "a normal stack is allowed" );

			var limit = StackServerHost.Check( me, prop, StackFixture.Request( 51 ), now );
			check.Equal( "stack.refuse.limit", limit?.Reason, "over the per-stack limit" );
			check.Equal( "50", limit?.Tokens?["max"], "the limit phrase shows the limit" );
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 50 ), now ), "exactly at the limit is allowed" );
			policy.MaxPerStack = 0;
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 400 ), now ), "0 means no per-stack limit" );
			policy.Reset();

			var player = StackServerHost.State().For( me );
			player.Active = StackFixture.Job( prop, StackFixture.Request( 1 ) );
			check.Equal( "stack.refuse.busy", StackServerHost.Check( me, prop, StackFixture.Request( 1 ), now )?.Reason, "a stack is still running" );
			player.Active.Stop();
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 1 ), now ), "allowed once it is done" );
			player.Active = null;

			policy.MaxTotalProps = 3;
			for ( int i = 0; i < 2; i++ )
			{
				var copy = new GameObject( true, "stack_test_copy" );
				extras.Add( copy );
				player.Copies.Add( copy );
			}
			var total = StackServerHost.Check( me, prop, StackFixture.Request( 2 ), now );
			check.Equal( "stack.refuse.total", total?.Reason, "over the total" );
			check.Equal( "3", total?.Tokens?["max"], "the total phrase shows the total" );
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 1 ), now ), "up to the total is allowed" );
			extras[0].DestroyImmediate();
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 2 ), now ), "removed copies don't count" );
			policy.Reset();

			policy.MaxStacksPerMinute = 1;
			player.Starts.Add( now - 5 );
			var rate = StackServerHost.Check( me, prop, StackFixture.Request( 1 ), now );
			check.Equal( "stack.refuse.rate", rate?.Reason, "too many stacks a minute" );
			check.Equal( "1", rate?.Tokens?["max"], "the rate phrase shows the rate" );
			check.Equal( null, StackServerHost.Check( me, prop, StackFixture.Request( 1 ), now + 60 ), "allowed after the minute" );
			policy.Reset();

			// Place the source inside the world with room for nine steps but not ten.
			var far = StackFixture.Request( 9 );
			far.Layout.Direction = StackDirection.Up;
			far.Layout.Offset = new Vector3( 0, 0, StackRequest.MaxOffset );
			var step = StackSource.Bounds( prop ).Size.z + StackRequest.MaxOffset;
			prop.WorldPosition = Vector3.Up * (StackPlacement.WorldLimit - 9.5f * step);
			check.Equal( null, StackServerHost.Check( me, prop, far, now ), "nine copies stay inside the world" );
			far.Count = 10;
			check.Equal( "stack.refuse.out_of_world", StackServerHost.Check( me, prop, far, now )?.Reason, "a stack leaving the world" );
			far.Count = 20;
			check.Equal( "stack.refuse.out_of_world", StackServerHost.Check( me, prop, far, now )?.Reason, "the larger host batch also leaves the world" );
		}
		finally
		{
			StackFixture.Destroy( extras );
			StackFixture.Destroy( new[] { prop, plain } );
			StackFixture.ResetHost();
		}

		return check.Result();
	}
}
