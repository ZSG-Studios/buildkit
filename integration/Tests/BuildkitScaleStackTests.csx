/// <summary>
/// Scale: 20 stacks of 50 chain-welded, no-collided copies queued at once, as if 20 players each
/// started one in the same tick (each job is its own queue entry, the way StackServerHost.Begin
/// queues one per player; the harness has one connection, so every job is owned by it). Runs
/// StackServerHost.Tick until the queue is empty and measures the spawn work per tick: copies placed,
/// milliseconds, and the total. No tick places more than the policy's per-stack and server-wide
/// spawn budgets allow, and every stack gets its first turn within a round of the shared budget.
/// Budgets are several times the measured numbers (integration/Docs/Scale.md).
/// </summary>
public static class BuildkitScaleStackTests
{
	const int Players = 20;
	const int PerStack = 50;

	// Budgets, milliseconds.
	const double TickBudget = 50;
	const double TotalBudget = 1000;

	public static string Run()
	{
		var check = new BuildkitCheck();
		var scale = new BuildkitScale( "stack 20 x 50" );
		var rig = new BuildkitRig( 8 );
		var state = StackServerHost.State();
		try
		{
			var policy = StackServerHost.Policy();
			var request = new StackRequest { Count = PerStack, Weld = StackWeld.Chain, NoCollide = true, Freeze = true };
			var jobs = new List<StackJob>();
			for ( var i = 0; i < Players; i++ )
			{
				var source = rig.Prop( new Vector3( (i % 5) * 120f, (i / 5) * 120f, 0f ), "bk_scale_stack" );
				var job = new StackJob( rig.Caller, source, request, StackServerHost.Placements( source, request ), null );
				jobs.Add( job );
				state.Queue.Add( job );
			}

			var ticks = new List<double>();
			var placed = new List<double>();
			var everyStackStarted = -1;

			// The most copies one tick may place: SpawnsPerTick per stack, and SpawnsPerTickTotal for
			// all of them together when the policy sets one (shared round-robin).
			var cap = Players * Math.Max( 1, policy.SpawnsPerTick );
			if ( policy.SpawnsPerTickTotal > 0 ) cap = Math.Min( cap, policy.SpawnsPerTickTotal );
			var turn = (int)Math.Ceiling( Players * Math.Max( 1, policy.SpawnsPerTick ) / (double)cap );

			var total = BuildkitScale.Start();
			var guard = PerStack * Players + 10;
			while ( state.Queue.Count > 0 && guard-- > 0 )
			{
				var before = jobs.Sum( x => x.Copies().Count );
				var watch = BuildkitScale.Start();
				StackServerHost.Tick();
				ticks.Add( BuildkitScale.Ms( watch ) );
				placed.Add( jobs.Sum( x => x.Copies().Count ) - before );
				if ( everyStackStarted < 0 && jobs.All( x => x.Copies().Count > 0 ) ) everyStackStarted = ticks.Count;
			}

			var totalMs = BuildkitScale.Ms( total );
			foreach ( var job in jobs ) rig.Track( job.Copies() );

			check.Equal( 0, state.Queue.Count, "every stack finished" );
			check.Equal( Players * PerStack, jobs.Sum( x => x.Copies().Count( c => c.IsValid() ) ), "every copy was placed" );
			check.True( placed.Max() <= cap, $"no tick places more than the policy allows ({placed.Max()}, at most {cap})" );
			check.True( everyStackStarted > 0 && everyStackStarted <= turn + 1, $"every stack gets a turn within {turn + 1} ticks (took {everyStackStarted})" );
			scale.Add( "spawns_per_tick_per_stack", policy.SpawnsPerTick );
			scale.Add( "spawns_per_tick_total", policy.SpawnsPerTickTotal );
			scale.Add( "ticks_until_every_stack_started", everyStackStarted );
			scale.Add( "copies_per_tick_max", placed.Max() );
			scale.Add( "ticks", ticks.Count );
			scale.Series( "tick_ms", ticks );
			scale.Add( "ms_per_copy", ticks.Sum() / Math.Max( 1, placed.Sum() ) );
			scale.Add( "total_ms", totalMs );
			check.True( ticks.Max() < TickBudget, $"the busiest stack tick took {ticks.Max():0} ms (budget {TickBudget})" );
			check.True( totalMs < TotalBudget, $"20 stacks of 50 took {totalMs:0} ms of host time (budget {TotalBudget})" );
		}
		finally
		{
			rig.Clean();
		}

		return scale.Finish( check );
	}
}
