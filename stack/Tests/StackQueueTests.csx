/// <summary>
/// Start queues a stack and creates the runner; Tick places the policy's spawns per tick; the player
/// is busy until it is done, and its copies count toward the total.
/// </summary>
public static class StackQueueTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var me = Connection.Local;
		var prop = StackFixture.Prop();
		var placed = new List<GameObject>();
		List<GameObject> finished = null;

		try
		{
			StackServerHost.Policy().SpawnsPerTick = 2;
			// Counts, not time: no copy-time limit (StackBudgetTests covers it).
			StackServerHost.Policy().CopyMsPerTick = 0;
			var refusal = StackServerHost.Start( me, prop, StackFixture.Request( 5 ), new StackJobEvents
			{
				Spawned = ( GameObject copy, int left ) => placed.Add( copy ),
				Finished = ( List<GameObject> copies ) => finished = copies
			} );
			check.Equal( null, refusal?.Reason, "the stack is queued" );
			check.Equal( 1, StackServerHost.State().Queue.Count, "one job queued" );
			check.Equal( 1, Game.ActiveScene.GetAll<StackQueueRunner>().Count(), "the runner exists" );
			StackQueueRunner.Ensure( Game.ActiveScene );
			check.Equal( 1, Game.ActiveScene.GetAll<StackQueueRunner>().Count(), "only one runner" );
			check.Equal( 0, placed.Count, "nothing placed before a tick" );

			var player = StackServerHost.State().For( me );
			check.True( player.IsBusy(), "the player is busy" );
			check.Equal( "stack.refuse.busy", StackServerHost.Start( me, prop, StackFixture.Request( 1 ), null )?.Reason, "a second stack waits" );
			check.Equal( 1, player.Starts.Count, "the refused stack wasn't counted for the rate" );

			StackServerHost.Tick();
			check.Equal( 2, placed.Count, "two per tick" );
			StackServerHost.Tick();
			StackServerHost.Tick();
			check.Equal( 5, placed.Count, "all placed after three ticks" );
			check.Equal( 5, finished?.Count ?? -1, "finished reported" );
			check.Equal( 0, StackServerHost.State().Queue.Count, "done jobs leave the queue" );
			check.True( !player.IsBusy(), "not busy once done" );
			check.Equal( 5, player.Alive(), "the copies count for the player" );

			StackServerHost.Policy().MaxTotalProps = 6;
			check.Equal( "stack.refuse.total", StackServerHost.Start( me, prop, StackFixture.Request( 2 ), null )?.Reason, "the copies count toward the total" );
			StackFixture.Destroy( placed[0] );
			StackFixture.Destroy( placed[1] );
			check.Equal( null, StackServerHost.Start( me, prop, StackFixture.Request( 2 ), new StackJobEvents { Spawned = ( GameObject copy, int left ) => placed.Add( copy ) } )?.Reason, "undone copies free the total" );

			StackServerHost.Clear( Game.ActiveScene );
			check.Equal( 0, StackServerHost.State().Queue.Count, "clear empties the queue" );
			check.Equal( 0, StackServerHost.State().Players.Count, "clear forgets players" );
		}
		finally
		{
			StackFixture.ResetHost();
			StackFixture.Destroy( placed );
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
