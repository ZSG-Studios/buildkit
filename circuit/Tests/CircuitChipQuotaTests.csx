/// <summary>
/// Chip quotas: an endless loop halts the chip with an error (shown on it) instead of stalling
/// the host, other chips and the next tick still run, the CPU-time quota and the soft (averaged)
/// quota halt too, a stall of the host doesn't halt a chip, deep recursion halts cleanly, and a reset brings a halted chip back.
/// </summary>
public static class CircuitChipQuotaTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			var other = rig.Chip( "@outputs Ticks\nevent tick() { Ticks++ }" );
			var started = DateTime.UtcNow;
			var endless = rig.Chip( "@outputs X\nwhile (1) { X++ }" );
			var took = (DateTime.UtcNow - started).TotalMilliseconds;
			check.True( CircuitChipTestRig.Error( endless ).Contains( "quota" ), "an endless loop halts: " + CircuitChipTestRig.Error( endless ) );
			check.True( CircuitChipTestRig.Error( endless ).Contains( "line 2" ), "the error says where" );
			check.True( took < 2000, "the host wasn't stalled (" + took + " ms)" );
			check.True( !endless.Running, "the chip shows it isn't running" );

			rig.Run( 2 );
			check.Equal( 2.0, CircuitTestRig.Number( other, "Ticks" ), "other chips keep running the next ticks" );

			var later = rig.Chip( "@outputs Ticks\nevent tick() { Ticks++\nif (Ticks > 2) { while (1) { } } }" );
			rig.Run( 2 );
			check.True( later.Running, "fine while it behaves" );
			rig.Run( 1 );
			check.True( !later.Running, "an endless loop in an event halts too" );
			rig.Run( 1 );
			check.Equal( 2.0, CircuitTestRig.Number( later, "Ticks" ), "a halted chip runs no more (and the halted run changes no output)" );

			CircuitChipSystem.Restart( endless );
			check.True( CircuitChipTestRig.Error( endless ).Contains( "quota" ), "a reset runs it again (and it halts again)" );

			// Run time: a tiny time quota halts a heavy loop that is within the ops quota.
			policy.OpsPerTick = 100000000;
			policy.TimePerRunMs = 1;
			var heavy = rig.Chip( "@outputs X\nfor (I = 1, 1000000) { X += I }" );
			check.True( CircuitChipTestRig.Error( heavy ).Contains( "Run time quota" ), "the run time quota halts: " + CircuitChipTestRig.Error( heavy ) );
			policy.Reset();

			// The run time quota is per run: time spent by earlier runs in the same tick (several
			// chat messages, a busy host) doesn't count against the next run.
			check.True( policy.TimePerRunMs >= 5, "the default run time quota leaves a run 5 ms" );
			check.True( policy.ServerTimePerTickMs + policy.TimePerRunMs <= 8, "and the chip lane plus the one run it always admits stay within the 8 ms Buildkit budget" );
			var timed = new CircuitChipQuota();
			for ( var i = 0; i < 3; i++ )
			{
				timed.Start();
				var wait = System.Diagnostics.Stopwatch.StartNew();
				while ( wait.Elapsed.TotalMilliseconds < 3 ) { }
				timed.Stop();
			}

			policy.TimePerRunMs = 5;
			timed.Start();
			var spent = timed.Spend( CircuitChipQuota.CheckEvery, policy );
			timed.Stop();
			check.Equal( null, spent, "9 ms of earlier runs don't halt a new run under the 5 ms run quota this test sets" );
			check.True( timed.TickMs >= 9, "but they count for the tick: " + timed.TickMs );
			timed.EndTick( policy );
			check.True( timed.LastTickMs >= 9 && timed.TickMs == 0, "EndTick closes the tick" );
			policy.Reset();

			// Soft CPU quota: time over the soft average builds debt until the burst runs out.
			policy.SoftTimePerTickMs = 0;
			policy.TimeBurstMs = 0.0001f;
			var slow = rig.Chip( "@outputs X\nevent tick() { X++ }" );
			rig.Run( 2 );
			check.True( CircuitChipTestRig.Error( slow ).Contains( "Soft CPU" ), "sustained CPU use halts: " + CircuitChipTestRig.Error( slow ) );
			policy.Reset();

			Stalls( check, rig );

			// Many short runs in one tick (chat) don't add up to a halt.
			var listener = rig.Chip( "@persist N\nevent chat(Who:entity, Said:string, T:number) { for (I = 1, 10) { N++ } }" );
			rig.Run( 1 );
			for ( var i = 0; i < 50; i++ ) CircuitChipSystem.Chat( listener, Connection.Local, "hi" );
			check.Equal( "", CircuitChipTestRig.Error( listener ), "fifty chat runs in one tick are fine" );
			// They run while the owner's chip time lasts; past it the latest line waits for a turn.
			var ran = CircuitChipTestRig.Number( listener, "N" );
			check.True( ran >= 10 && ran <= 500, "they ran until the owner's chip time was spent: " + ran );
			var held = CircuitChipSystem.Machine( listener ).PendingSaid is not null;
			check.True( ran == 500 || held, "a line past the budget is held, not lost" );
			rig.Run( 2 );
			check.Equal( ran + (held ? 10 : 0), CircuitChipTestRig.Number( listener, "N" ), "and runs on its next turn" );

			// Soft quota: over the soft limit every tick builds debt until the burst runs out.
			policy.SoftOpsPerTick = 100;
			policy.TimePerRunMs = 1000;
			policy.SoftTimePerTickMs = 1000;
			policy.OpsBurst = 1000;
			var busy = rig.Chip( "@outputs X\nevent tick() { for (I = 1, 200) { X++ } }" );
			rig.Run( 3 );
			check.True( busy.Running, "a few busy ticks are allowed" );
			rig.Run( 30 );
			check.True( CircuitChipTestRig.Error( busy ).Contains( "Soft" ), "sustained overuse halts: " + CircuitChipTestRig.Error( busy ) );
			policy.Reset();

			var recursion = rig.Chip( "@outputs X\nfunction number f(N) { return f(N + 1) }\nX = f(1)" );
			check.True( !recursion.Running, "endless recursion halts: " + CircuitChipTestRig.Error( recursion ) );

			var deep = "@outputs X\n" + string.Concat( Enumerable.Repeat( "if (1) {\n", 40 ) ) + "X = 1\n" + new string( '}', 40 );
			check.True( CircuitChipTestRig.Errors( deep ).Contains( "deeply" ), "very deep blocks are refused when compiling" );

			check.True( CircuitChipTestRig.Errors( "X = \"" + new string( 'a', 10 ) + "\"" ).Length == 0, "sanity" );
			var big = rig.Chip( "@outputs X\nS = \"aaaaaaaaaaaaaaaa\"\nwhile (1) { S += S }" );
			check.True( CircuitChipTestRig.Error( big ).Contains( "String" ), "strings can't grow past the limit: " + CircuitChipTestRig.Error( big ) );

			// The memory walk after a run is timed into the tick and its timer is stopped again (how
			// long it takes isn't deterministic enough to assert; see README Known limits).
			policy.TimePerRunMs = 1000;
			var stored = rig.Chip( "@persist A:array\nA[4096, number] = 1" );
			var storedQuota = CircuitChipTestRig.Runtime( stored ).Quota;
			check.True( stored.Running, "a chip holding memory runs" );
			check.Equal( 0.0, storedQuota.RunMs, "no timer is left running after the run and its memory walk" );
			check.True( storedQuota.TickMs > 0 || storedQuota.LastTickMs > 0, "the run counted toward CPU time" );
			policy.Reset();

			check.True( endless.Ops >= 0 && other.Ops >= 0, "ops are published" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	// The run limit is wall-clock time, so a stall of the host during a run counts too. It doesn't
	// halt the chip; three such runs close together do, and so does work that is slow all along.
	static void Stalls( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = new CircuitChipPolicy();
		var clock = CircuitClock.State();
		var chip = rig.Chip( "@persist N\nevent tick() {\nfor (I = 1, 100) { N++ }\n}" );
		var machine = CircuitChipSystem.Machine( chip );
		check.True( machine is not null, "the stalled chip compiles: " + chip.Error );
		if ( machine is null ) return;

		var previous = clock.Override;
		var now = 1000.0;
		try
		{
			clock.Override = () => now;
			var stalled = new CircuitChipQuota();
			for ( var run = 1; run <= 2; run++ )
			{
				stalled.Start();
				now += 1;
				check.Equal( null, stalled.Spend( CircuitChipQuota.CheckEvery, policy ), "a run starts within its time" );
				now += 1500;
				check.Equal( null, stalled.Spend( CircuitChipQuota.CheckEvery, policy ), $"stall {run} doesn't halt the chip" );
				now += 1;
				check.Equal( null, stalled.Spend( CircuitChipQuota.CheckEvery, policy ), "nor does the rest of that run" );
				stalled.Stop();
				check.Equal( null, stalled.EndTick( policy ), "nor does the soft quota" );
				check.Equal( run, stalled.SlowRuns, "a stalled run counts once" );
			}
			check.True( stalled.TimeDebt <= 2 * CircuitChipQuota.MaxStretchMs, $"two 1.5 s stalls build little debt ({stalled.TimeDebt:0.0} ms)" );

			stalled.Start();
			now += 6;
			check.True( (stalled.Spend( CircuitChipQuota.CheckEvery, policy ) ?? "").Contains( "Run time quota" ), "the third slow run halts" );
			stalled.Stop();

			var calm = new CircuitChipQuota { SlowRuns = 2 };
			for ( var i = 1; i < CircuitChipQuota.ForgiveTicks; i++ ) calm.EndTick( policy );
			check.Equal( 2, calm.SlowRuns, "slow runs are kept for a while" );
			calm.EndTick( policy );
			check.Equal( 1, calm.SlowRuns, "then one is forgiven" );

			// 1 ms between checks: over 5 ms at the sixth, and over it without its longest stretch at the seventh.
			var heavy = new CircuitChipQuota();
			heavy.Start();
			var checks = 0;
			string reason = null;
			while ( reason is null && checks < 20 )
			{
				now += 1;
				checks++;
				reason = heavy.Spend( CircuitChipQuota.CheckEvery, policy );
			}
			heavy.Stop();
			check.Equal( 7, checks, "work that is slow all along halts in its first run, one check past the limit" );

			// The same through a real chip: 500 ms pass before its first time check.
			var runtime = machine.Runtime;
			clock.Override = () => runtime.Quota.TickOps < CircuitChipQuota.CheckEvery ? 1000.0 : 1500.0;
			for ( var run = 1; run <= 2; run++ )
			{
				machine.Fire( "tick", null );
				check.True( !runtime.Halted, $"the chip survives stall {run}: " + chip.Error );
				check.Equal( 100.0 * run, CircuitChipTestRig.Number( chip, "N" ), "and finishes that run" );
				check.True( machine.EndTick( 0.02f ), "and its tick" );
			}
			machine.Fire( "tick", null );
			check.True( runtime.Halted && CircuitChipTestRig.Error( chip ).Contains( "Run time quota" ), "the third in a row halts it: " + chip.Error );
		}
		finally
		{
			clock.Override = previous;
		}
	}
}
