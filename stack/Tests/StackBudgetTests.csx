/// <summary>
/// The copy lane: every step places at most <c>SpawnsPerTickTotal</c> copies and spends at most
/// <c>CopyMsPerTick</c> plus one copy, handed out by owner in turn (each step starts with the owner
/// after the last one served), so 64 owners are all served within ceil(64 / 16) + 1 steps and an owner
/// with three stacks gets no more turns than one with one. A catch-up step places nothing. Time is
/// driven through <c>StackClock</c>'s override (each copy costs a set number of milliseconds), so the
/// counts are exact; one real-clock run is logged as the measurement.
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
		var clock = new double[] { 1000.0 };
		var perCopy = new double[] { 0.0 };

		try
		{
			for ( int i = 0; i < 5; i++ )
				props.Add( StackFixture.Prop( StackFixture.Origin + new Vector3( i * 300, 0, 0 ), Rotation.Identity ) );

			// Counts first, without a time limit: five owners' stacks of 10, 4 each per step, 6 per step in all.
			policy.CopyMsPerTick = 0;
			policy.SpawnsPerTick = 4;
			policy.SpawnsPerTickTotal = 6;
			for ( int i = 0; i < 5; i++ )
				jobs.Add( Queue( state, props[i], 10, null ) );

			var now = 1000f;
			StackServerHost.Tick( now );
			check.Equal( "4,2,0,0,0", Counts( jobs ), "step 1: the first owner gets 4, the next the 2 left" );
			StackServerHost.Tick( now += 0.01f );
			check.Equal( "4,2,4,2,0", Counts( jobs ), "step 2 starts after the last owner served" );
			StackServerHost.Tick( now += 0.01f );
			check.Equal( "6,2,4,2,4", Counts( jobs ), "step 3 goes round to the first again" );

			var ticks = 3;
			var placed = Total( jobs );
			while ( state.Queue.Count > 0 && ticks < 50 )
			{
				StackServerHost.Tick( now += 0.01f );
				ticks++;
				var after = Total( jobs );
				if ( state.Queue.Count > 0 ) check.Equal( 6, after - placed, $"step {ticks} places the whole cap" );
				check.True( after - placed <= 6, $"step {ticks} stays within the cap" );
				check.True( Spread( jobs ) <= 4, $"step {ticks}: no owner is more than one turn ahead ({Counts( jobs )})" );
				placed = after;
			}
			check.Equal( 50, placed, "every copy placed" );
			check.Equal( 9, ticks, "50 copies at 6 a step take 9 steps" );
			check.Equal( 0, state.Owners.Count, "every owner left the ring" );
			check.Equal( 0, state.JobsByOwner.Count, "and the job lists" );
			Drop( jobs );

			// 0 lifts the server cap: each owner gets their own spawns per step.
			policy.SpawnsPerTickTotal = 0;
			for ( int i = 0; i < 3; i++ )
				jobs.Add( Queue( state, props[i], 10, null ) );
			StackServerHost.Tick( now += 0.01f );
			check.Equal( "4,4,4", Counts( jobs ), "no server cap: 4 each" );
			StackServerHost.Clear( Game.ActiveScene );
			Drop( jobs );

			// The time lane, with each copy costing 0.2 ms: at most the limit (0.75) plus one copy a step.
			policy.Reset();
			StackClock.State().Override = () => clock[0];
			perCopy[0] = 0.2;
			for ( int i = 0; i < 10; i++ )
				jobs.Add( Queue( state, props[i % props.Count], 10, Costing( clock, perCopy ) ) );
			placed = 0;
			for ( int t = 0; t < 8; t++ )
			{
				StackServerHost.Tick( now += 0.01f );
				var after = Total( jobs );
				var copies = state.Copies;
				check.True( after - placed >= 1, $"timed step {t}: the first copy always goes" );
				check.True( after - placed <= 4, $"timed step {t}: at most 0.75 ms plus one 0.2 ms copy ({after - placed} copies)" );
				check.True( copies.Spent <= copies.LimitMs + copies.LargestItemMs, $"timed step {t}: spent {copies.Spent:0.00} within the limit plus one copy" );
				check.True( copies.Within( 0 ), $"timed step {t}: the lane's own bound" );
				placed = after;
			}

			// A catch-up step places nothing.
			StackServerHost.Tick( now += 0.01f, true );
			check.Equal( placed, Total( jobs ), "a catch-up step places nothing" );
			check.True( state.Copies.Skipped && state.Removal.Skipped, "both lanes skipped it" );
			StackServerHost.Clear( Game.ActiveScene );
			Drop( jobs );

			// 64 owners with one copy each, 0.04 ms a copy: 16 a step, so all served within ceil(64 / 16) + 1 steps.
			perCopy[0] = 0.04;
			var firstServed = new Dictionary<StackJob, int>();
			for ( int i = 0; i < 64; i++ )
				jobs.Add( Queue( state, props[i % props.Count], 1, Costing( clock, perCopy ) ) );
			var bound = (int)Math.Ceiling( 64 / 16.0 ) + 1;
			for ( int t = 1; t <= bound + 2 && state.Queue.Count > 0; t++ )
			{
				StackServerHost.Tick( now += 0.01f );
				foreach ( var job in jobs )
					if ( job.Copies().Count > 0 && !firstServed.ContainsKey( job ) ) firstServed[job] = t;
			}
			check.Equal( 64, firstServed.Count, "all 64 owners placed their copy" );
			var latest = firstServed.Count == 0 ? 0 : firstServed.Values.Max();
			check.True( latest <= bound, $"the last owner was first served in step {latest}, within {bound}" );
			StackServerHost.Clear( Game.ActiveScene );
			Drop( jobs );

			// One owner with three stacks gets no more turns than one with one.
			perCopy[0] = 0.2;
			var busy = Guid.NewGuid();
			var single = Guid.NewGuid();
			var busyJobs = new List<StackJob>();
			for ( int i = 0; i < 3; i++ )
			{
				var job = Queue( state, props[i], 10, Costing( clock, perCopy ), busy );
				busyJobs.Add( job );
				jobs.Add( job );
			}
			var singleJob = Queue( state, props[3], 30, Costing( clock, perCopy ), single );
			jobs.Add( singleJob );
			for ( int t = 0; t < 6; t++ )
			{
				StackServerHost.Tick( now += 0.01f );
				var busyCopies = Total( busyJobs );
				var singleCopies = singleJob.Copies().Count;
				check.True( busyCopies <= singleCopies + policy.SpawnsPerTick, $"step {t}: three stacks ({busyCopies}) aren't ahead of one ({singleCopies}) by more than a turn" );
			}
			check.True( busyJobs[0].Copies().Count > 0 && busyJobs[2].Copies().Count == 0, "the busy owner's stacks go oldest first" );
			StackClock.State().Override = null;
			StackServerHost.Clear( Game.ActiveScene );
			Drop( jobs );

			// Measured with the real clock: 64 owners' stacks of 2 under the default policy.
			policy.Reset();
			for ( int i = 0; i < 64; i++ )
				jobs.Add( Queue( state, props[i % props.Count], 2, null ) );
			var timings = new List<double>();
			var perTick = new List<int>();
			placed = 0;
			for ( int t = 0; t < 200 && state.Queue.Count > 0; t++ )
			{
				var watch = System.Diagnostics.Stopwatch.StartNew();
				StackServerHost.Tick( now += 0.01f );
				watch.Stop();
				timings.Add( watch.Elapsed.TotalMilliseconds );
				var after = Total( jobs );
				perTick.Add( after - placed );
				check.True( after - placed <= policy.SpawnsPerTickTotal, $"real step {t}: within the cap of 16" );
				placed = after;
			}
			check.Equal( 128, placed, "every copy placed" );
			Log.Info( $"Stack measure: 64 queued stacks of 2, default policy: {timings.Count} steps, worst step {timings.Max():0.00} ms, average {timings.Average():0.00} ms, copies per step {perTick.Min()}-{perTick.Max()}" );

			// The tick reuses its buffers.
			check.True( state.QueueSnapshot() == state.QueueSnapshot(), "the queue snapshot is reused" );
			check.True( state.Connected( Connection.All ) == state.Connected( Connection.All ), "the connected set is reused" );
		}
		finally
		{
			StackClock.State().Override = null;
			StackOwners.Clear();
			Drop( jobs );
			StackFixture.ResetHost();
			StackFixture.Destroy( props );
		}

		return check.Result();
	}

	// A frozen stack of count from source for a new simulated owner, queued the way tests do.
	static StackJob Queue( StackServerState state, GameObject source, int count, StackJobEvents events )
		=> Queue( state, source, count, events, Guid.NewGuid() );

	// The same for a given simulated owner.
	static StackJob Queue( StackServerState state, GameObject source, int count, StackJobEvents events, Guid owner )
	{
		var job = StackFixture.Job( source, new StackRequest { Count = count, Freeze = true }, events );
		job.OwnerId = owner;
		StackOwners.State().Simulated.Add( job.OwnerId );
		state.Queue.Add( job );
		return job;
	}

	// Each copy moves the test clock on by perCopy[0] milliseconds.
	static StackJobEvents Costing( double[] clock, double[] perCopy )
		=> new StackJobEvents { Spawned = ( GameObject copy, int left ) => clock[0] += perCopy[0] };

	static void Drop( List<StackJob> jobs )
	{
		foreach ( var job in jobs ) StackFixture.Destroy( job.Copies() );
		jobs.Clear();
	}

	static string Counts( List<StackJob> jobs ) => string.Join( ",", jobs.Select( job => job.Copies().Count ) );

	static int Total( List<StackJob> jobs ) => jobs.Sum( job => job.Copies().Count );

	static int Spread( List<StackJob> jobs )
	{
		var running = jobs.Where( job => !job.Done ).Select( job => job.Copies().Count ).ToList();
		return running.Count == 0 ? 0 : running.Max() - running.Min();
	}
}
