/// <summary>
/// The server-wide spawn budget per tick: every tick places at most <c>SpawnsPerTickTotal</c> copies
/// over all queued stacks, handed out round-robin so every stack gets its turn; 0 lifts it. The tick
/// reuses its buffers instead of allocating.
/// </summary>
public static class StackBudgetTests
{
	public static string Run()
	{
		var check = new StackCheck();
		StackFixture.ResetHost();
		var state = StackServerHost.State();
		var policy = StackServerHost.Policy();
		var props = new List<GameObject>();
		var jobs = new List<StackJob>();

		try
		{
			// Five stacks of 10, 4 per stack per tick, 6 per tick in all.
			policy.SpawnsPerTick = 4;
			policy.SpawnsPerTickTotal = 6;
			for ( int i = 0; i < 5; i++ )
			{
				var prop = StackFixture.Prop( StackFixture.Origin + new Vector3( i * 300, 0, 0 ), Rotation.Identity );
				props.Add( prop );
				var job = StackFixture.Job( prop, new StackRequest { Count = 10, Freeze = true } );
				jobs.Add( job );
				state.Queue.Add( job );
			}

			var now = 1000f;
			StackServerHost.Tick( now );
			check.Equal( "4,2,0,0,0", Counts( jobs ), "tick 1: the first stack gets 4, the next the 2 left" );
			StackServerHost.Tick( now += 0.01f );
			check.Equal( "4,2,4,2,0", Counts( jobs ), "tick 2 starts after the last stack served" );
			StackServerHost.Tick( now += 0.01f );
			check.Equal( "6,2,4,2,4", Counts( jobs ), "tick 3 goes round to the first again" );

			var ticks = 3;
			var placed = Total( jobs );
			while ( state.Queue.Count > 0 && ticks < 50 )
			{
				StackServerHost.Tick( now += 0.01f );
				ticks++;
				var after = Total( jobs );
				if ( state.Queue.Count > 0 ) check.Equal( 6, after - placed, $"tick {ticks} places the whole budget" );
				check.True( after - placed <= 6, $"tick {ticks} stays within the budget" );
				check.True( Spread( jobs ) <= 4, $"tick {ticks}: no stack is more than one turn ahead ({Counts( jobs )})" );
				placed = after;
			}
			check.Equal( 50, placed, "every copy placed" );
			check.Equal( 9, ticks, "50 copies at 6 a tick take 9 ticks" );
			foreach ( var job in jobs ) StackFixture.Destroy( job.Copies() );
			jobs.Clear();

			// 0 lifts the server budget: each stack gets its own spawns per tick.
			policy.SpawnsPerTickTotal = 0;
			for ( int i = 0; i < 3; i++ )
			{
				var job = StackFixture.Job( props[i], new StackRequest { Count = 10, Freeze = true } );
				jobs.Add( job );
				state.Queue.Add( job );
			}
			StackServerHost.Tick( now += 0.01f );
			check.Equal( "4,4,4", Counts( jobs ), "no server budget: 4 each" );
			StackServerHost.Clear( Game.ActiveScene );
			foreach ( var job in jobs ) StackFixture.Destroy( job.Copies() );
			jobs.Clear();

			// A busy server: 64 players' stacks of 2 under the default budget of 32 a tick.
			policy.Reset();
			for ( int i = 0; i < 64; i++ )
			{
				var job = StackFixture.Job( props[i % props.Count], new StackRequest { Count = 2, Freeze = true } );
				jobs.Add( job );
				state.Queue.Add( job );
			}
			var timings = new List<double>();
			var perTick = new List<int>();
			placed = 0;
			for ( int t = 0; t < 10 && state.Queue.Count > 0; t++ )
			{
				var watch = System.Diagnostics.Stopwatch.StartNew();
				StackServerHost.Tick( now += 0.01f );
				watch.Stop();
				timings.Add( watch.Elapsed.TotalMilliseconds );
				var after = Total( jobs );
				perTick.Add( after - placed );
				placed = after;
			}
			check.Equal( "32,32,32,32", string.Join( ",", perTick ), "64 stacks of 2 at 32 a tick: 4 ticks of 32" );
			Log.Info( $"Stack measure: 64 queued stacks, 32 copies per tick, tick ms {string.Join( ", ", timings.Select( ms => ms.ToString( "0.00" ) ) )}" );

			// The tick reuses its buffers.
			check.True( state.QueueSnapshot() == state.QueueSnapshot(), "the queue snapshot is reused" );
			check.True( state.Connected( Connection.All ) == state.Connected( Connection.All ), "the connected set is reused" );
		}
		finally
		{
			foreach ( var job in jobs ) StackFixture.Destroy( job.Copies() );
			StackFixture.ResetHost();
			StackFixture.Destroy( props );
		}

		return check.Result();
	}

	static string Counts( List<StackJob> jobs ) => string.Join( ",", jobs.Select( job => job.Copies().Count ) );

	static int Total( List<StackJob> jobs ) => jobs.Sum( job => job.Copies().Count );

	static int Spread( List<StackJob> jobs )
	{
		var running = jobs.Where( job => !job.Done ).Select( job => job.Copies().Count ).ToList();
		return running.Count == 0 ? 0 : running.Max() - running.Min();
	}
}
