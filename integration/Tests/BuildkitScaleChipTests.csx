/// <summary>
/// Scale: 200 chips of one owner running a busy loop in every tick event. First each run spends just
/// under the soft (averaged) ops quota, which a chip may do forever; then just under the hard per-tick
/// quota. Chips take turns within the owner's and the server's chip time per tick
/// (OwnerTimePerTickMs, ServerTimePerTickMs), so the whole CircuitSystem tick stays bounded by those
/// quotas however many chips there are, and every chip still gets its turn. Measures the tick time,
/// turns per tick and how many ticks pass before every chip has run. Budgets are several times the
/// measured numbers (integration/Docs/Scale.md).
/// </summary>
public static class BuildkitScaleChipTests
{
	const int Chips = 200;
	const int BurstTicks = 20;

	// Share of each ops quota one run aims for.
	const double Near = 0.9;

	// Budgets, milliseconds per tick.
	const double SteadyTickBudget = 100;
	const double BurstTickBudget = 150;

	public static string Run()
	{
		var check = new BuildkitCheck();
		var scale = new BuildkitScale( "chip 200 busy chips" );
		var rig = new BuildkitRig( 3 );
		var policy = CircuitChipPolicy.Current();
		try
		{
			policy.MaxChipsPerPlayer = 0;
			policy.CompilesPerSecond = 0;

			// Only the ops quotas and the shared time budgets are under test: the per-run wall-clock
			// backstop gets room for a busy machine.
			policy.TimePerRunMs = 5000;

			// Calibrate: how many ops and how long one turn of the loop costs in this build.
			var probe = rig.Chip( new CircuitChipBundle { Source = Program( 100, 100 ) }, Vector3.Zero, "bk_scale_probe" );
			check.True( probe.Running, "the probe chip runs: " + probe.Error );
			CircuitSystem.Step( 0.015f );
			CircuitSystem.Step( 0.015f );
			var probeOps = CircuitChipSystem.Runtime( probe )?.Quota.LastTickOps ?? 0;
			check.True( probeOps > 0, "the probe spent ops" );
			if ( probeOps <= 0 ) return scale.Finish( check );
			var perTurn = probeOps / 100.0;
			probe.GameObject.DestroyImmediate();

			var steadyTurns = Math.Max( 1, (int)(policy.SoftOpsPerTick * Near / perTurn) );
			var burstTurns = Math.Max( 1, (int)(policy.OpsPerTick * Near / perTurn) );
			scale.Add( "ops_per_loop_turn", perTurn );
			scale.Add( "owner_time_per_tick_ms", policy.OwnerTimePerTickMs );
			scale.Add( "server_time_per_tick_ms", policy.ServerTimePerTickMs );

			var build = BuildkitScale.Start();
			var bundle = new CircuitChipBundle { Source = Program( steadyTurns, burstTurns ) };
			var chips = new List<CircuitChipComponent>();
			for ( var i = 0; i < Chips; i++ )
				chips.Add( rig.Chip( bundle, new Vector3( (i % 20) * 40f, (i / 20) * 40f, 0f ), "bk_scale_chip" ) );

			scale.Add( "place_and_compile_ms", BuildkitScale.Ms( build ) );
			check.Equal( Chips, chips.Count( x => x.Running ), "every chip runs" );

			// Steady: run until every chip has had a turn. At least one chip runs per tick, so that
			// takes at most one tick per chip.
			var steady = Measure( chips, Chips + 1, true, perTurn );
			scale.Series( "steady_tick_ms", steady.Ticks );
			scale.Add( "steady_turns_per_tick", steady.TurnsPerTick );
			scale.Add( "steady_run_ms", steady.RunMs );
			scale.Add( "steady_run_ops", steady.RunOps );
			scale.Add( "ticks_until_every_chip_ran", steady.EveryChipRan );
			scale.Add( "steady_runs_per_chip_min", steady.MinRuns );
			scale.Add( "steady_runs_per_chip_max", steady.MaxRuns );
			check.True( steady.EveryChipRan > 0, "every chip got a turn" );

			// Turns go to the chips that waited longest, so until every chip has run, runs differ by at
			// most one (the tick that gives the last chip its turn may give the first ones a second). A
			// rotation that only moves its start runs a chip several ticks in a row instead.
			check.True( steady.MaxRuns - steady.MinRuns <= 1, $"runs per chip stay within one of each other until every chip ran ({steady.MinRuns} to {steady.MaxRuns})" );
			check.True( steady.RunOps <= policy.OpsPerTick, $"a run stays under the hard quota ({steady.RunOps})" );
			check.True( steady.Ticks.Average() < SteadyTickBudget, $"a steady tick of 200 busy chips averages {steady.Ticks.Average():0.0} ms (budget {SteadyTickBudget})" );
			check.Equal( Chips, chips.Count( x => x.Running ), "a chip under the soft quota runs on" );

			// The ring's wait bound: over a full rotation, no chip waits longer for its next turn than
			// ceil(chips / turns per tick) + 1 ticks — the lateness the 64-player promise is about.
			var rotation = Measure( chips, Chips, false, perTurn );
			scale.Series( "rotation_tick_ms", rotation.Ticks );
			scale.Add( "rotation_turns_per_tick", rotation.TurnsPerTick );
			scale.Add( "rotation_max_gap_ticks", rotation.MaxGap );
			scale.Add( "rotation_fifo_gap_same_capacity", rotation.FifoGap );
			check.True( rotation.EveryChipRan > 0, "every chip ran during the measured rotation" );
			var gapBound = (int)Math.Ceiling( Chips / Math.Max( 1.0, rotation.TurnsPerTick ) ) + 1;
			check.True( rotation.MaxGap <= gapBound, $"no chip waits longer than {gapBound} ticks between turns (worst {rotation.MaxGap})" );

			// Burst: the heavy input switches every chip to the long loop.
			foreach ( var chip in chips )
			{
				if ( chip.Accept( "Heavy", CircuitValue.Of( 1.0 ) ) ) CircuitSystem.MarkDirty( chip );
			}

			CircuitSystem.Flush();
			var burst = Measure( chips, BurstTicks, false, perTurn );
			scale.Series( "burst_tick_ms", burst.Ticks );
			scale.Add( "burst_turns_per_tick", burst.TurnsPerTick );
			scale.Add( "burst_run_ms", burst.RunMs );
			scale.Add( "burst_run_ops", burst.RunOps );
			check.True( burst.RunOps <= policy.OpsPerTick, $"a burst run stays under the hard quota ({burst.RunOps})" );
			check.True( burst.RunOps > steady.RunOps * 2, "a burst run does more work than a steady one" );
			check.True( burst.Ticks.Max() < BurstTickBudget, $"the slowest burst tick of 200 chips took {burst.Ticks.Max():0.0} ms (budget {BurstTickBudget})" );
			check.Equal( Chips, chips.Count( x => x.Running ), "bursts under the hard quota don't halt a chip" );

			// What the same work would cost per tick if every chip ran every tick.
			scale.Add( "unshared_steady_tick_ms", Chips * steady.RunMs );
			scale.Add( "unshared_burst_tick_ms", Chips * burst.RunMs );
		}
		finally
		{
			rig.Clean();
			policy.Reset();
		}

		return scale.Finish( check );
	}

	// A chip that spends each tick event in a loop: a short one normally, a long one while Heavy is on.
	// Turns counts the tick events it ran.
	static string Program( int steadyTurns, int burstTurns )
		=> "@name Busy\n@inputs Heavy\n@persist N Turns\nevent tick() {\nTurns++\nif (Heavy) { for (I = 1, " + burstTurns + ") { N++ } } else { for (I = 1, " + steadyTurns + ") { N++ } }\n}";

	sealed class Sample
	{
		public List<double> Ticks = new();
		public double TurnsPerTick;
		public double RunMs;
		public double RunOps;
		public int EveryChipRan = -1;
		public double MinRuns;
		public double MaxRuns;
		public int MaxGap;
		public int FifoGap;
	}

	// Runs up to <paramref name="ticks"/> ticks, timing each (stopping early once every chip has run
	// when <paramref name="untilEveryChipRan"/>). A run's ops come from the loop turns it counted (N)
	// times the calibrated ops per loop turn, and its time from the tick time per turn run.
	static Sample Measure( List<CircuitChipComponent> chips, int ticks, bool untilEveryChipRan, double opsPerLoopTurn )
	{
		var sample = new Sample();
		var state = CircuitChipSystem.State();
		var turnsBefore = state.TurnsRun;
		var startTurns = chips.Select( x => Global( x, "Turns" ) ).ToList();
		var startLoops = chips.Select( x => Global( x, "N" ) ).ToList();
		var previousTurns = startTurns.ToArray();
		var lastRun = new int[chips.Count];
		var remaining = chips.Count;
		var fifo = new int[chips.Count];
		var head = 0;
		for ( var t = 0; t < ticks; t++ )
		{
			var watch = BuildkitScale.Start();
			CircuitSystem.Step( 0.015f );
			sample.Ticks.Add( BuildkitScale.Ms( watch ) );

			// Compare the actual wait to FIFO with the same number of completions on every tick.
			sample.FifoGap = Math.Max( sample.FifoGap, t + 1 - fifo[head] );
			// Read the program counters outside the timed tick. Include the wait for the first
			// turn and any unfinished wait at the end of the sample.
			for ( var i = 0; i < chips.Count; i++ )
			{
				sample.MaxGap = Math.Max( sample.MaxGap, t + 1 - lastRun[i] );
				var turns = Global( chips[i], "Turns" );
				if ( turns <= previousTurns[i] ) continue;
				if ( lastRun[i] == 0 ) remaining--;
				fifo[head] = t + 1;
				head = (head + 1) % chips.Count;
				previousTurns[i] = turns;
				lastRun[i] = t + 1;
			}

			if ( sample.EveryChipRan < 0 && remaining == 0 )
			{
				sample.EveryChipRan = t + 1;
				if ( untilEveryChipRan ) break;
			}
		}

		var turnsRun = state.TurnsRun - turnsBefore;
		sample.TurnsPerTick = turnsRun / (double)Math.Max( 1, sample.Ticks.Count );
		sample.RunMs = turnsRun > 0 ? sample.Ticks.Sum() / turnsRun : 0;

		var runs = 0.0;
		sample.MinRuns = double.MaxValue;
		var loops = 0.0;
		for ( var i = 0; i < chips.Count; i++ )
		{
			var chipRuns = Global( chips[i], "Turns" ) - startTurns[i];
			runs += chipRuns;
			sample.MinRuns = Math.Min( sample.MinRuns, chipRuns );
			sample.MaxRuns = Math.Max( sample.MaxRuns, chipRuns );
			loops += Global( chips[i], "N" ) - startLoops[i];
		}

		sample.RunOps = runs > 0 ? loops / runs * opsPerLoopTurn : 0;
		return sample;
	}

	// A number global of a running chip, or 0.
	static double Global( CircuitChipComponent chip, string name )
	{
		var machine = CircuitChipSystem.Machine( chip );
		var global = machine?.Code.Global( name );
		return global is not null && machine.Runtime.Globals[global.Slot] is double d ? d : 0;
	}
}
