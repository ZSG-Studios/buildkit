/// <summary>
/// Chips' 'removed' events share RemovedEventMsPerTick per step: 64 chips with a costly 'removed'
/// handler removed in one call (a cleanup, a Duplicator undo) spend at most that plus one run on
/// their events; the rest skip theirs, and every chip is still forgotten. One chip removed alone
/// still runs its event.
/// </summary>
public static class CircuitRemovedEventTests
{
	const string Costly = "@persist N\nevent removed(Resetting:number) { for (I = 1, 120) { N++ } }";

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		var state = CircuitChipSystem.State();
		try
		{
			policy.Reset();

			// Unbounded first (the old behaviour), for the record.
			policy.RemovedEventMsPerTick = 0;
			var unbounded = Remove( check, rig, 64, out var unboundedRuns );
			check.Equal( 64L, unboundedRuns, "without the budget every chip runs its event" );

			policy.Reset();
			var lane = state.RemovedEvents;
			var skipped = state.RemovedSkipped;
			var bounded = Remove( check, rig, 64, out var runs );
			check.True( runs >= 1 && runs < 64, $"with it only some run ({runs} of 64)" );
			check.Equal( 64L - runs, state.RemovedSkipped - skipped, "the rest are counted as skipped" );
			check.True( lane.Within( 0 ), $"event time stays within the lane plus one run ({lane.Spent:0.00} ms, largest {lane.LargestItemMs:0.00})" );
			check.True( lane.Spent <= policy.RemovedEventMsPerTick + policy.TimePerRunMs, $"so at most {policy.RemovedEventMsPerTick} + {policy.TimePerRunMs} ms ({lane.Spent:0.00})" );
			Log.Info( $"circuit: removing 64 chips with a costly 'removed' event took {unbounded:0.0} ms unbounded, {bounded:0.0} ms with RemovedEventMsPerTick {policy.RemovedEventMsPerTick} ({runs} events ran)" );

			// A single removal in a fresh step still runs its event.
			CircuitSystem.Step( 0.02f );
			var ran = state.RemovedRun;
			var one = rig.Chip( "@persist N\nevent removed(Resetting:number) { N++ }", new Vector3( 0, 0, 4400 ) );
			var machine = CircuitChipSystem.Machine( one );
			CircuitSystem.Step( 0.02f );
			one.GameObject.Enabled = false;
			check.Equal( ran + 1, state.RemovedRun, "one chip removed alone runs its event" );
			check.True( machine.Runtime.Globals.Any( x => x is double d && d == 1 ), "which ran its body" );
			check.True( CircuitChipSystem.Machine( one ) is null, "and the chip is forgotten" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	// Places count chips under one holder and removes them all in one call (disabling the holder).
	// Returns the call's time in ms and, in runs, how many 'removed' events ran.
	static double Remove( CircuitCheck check, CircuitChipTestRig rig, int count, out long runs )
	{
		var state = CircuitChipSystem.State();
		var holder = rig.Circuit.Object( "circuit_test_removed_holder", new Vector3( 0, 0, 4400 ) );
		var chips = new List<CircuitChipComponent>();
		for ( var i = 0; i < count; i++ )
		{
			// Nobody owns them, so MaxChipsPerPlayer doesn't apply.
			var go = new GameObject( holder, false, "circuit_test_removed_chip" );
			go.LocalPosition = new Vector3( (i % 8) * 20, (i / 8) * 20, 0 );
			var chip = go.AddComponent<CircuitChipComponent>();
			chip.Source = Costly;
			chip.CatalogId = "chip";
			state.Fresh.Add( chip );
			go.Enabled = true;
			chips.Add( chip );
		}

		check.True( chips.All( x => CircuitChipSystem.Machine( x ) is not null ), $"the {count} chips run" );
		CircuitSystem.Step( 0.02f );
		var before = state.RemovedRun;
		var started = CircuitClock.Now();
		holder.Enabled = false;
		var took = CircuitClock.Now() - started;
		runs = state.RemovedRun - before;
		check.True( chips.All( x => CircuitChipSystem.Machine( x ) is null ), "every removed chip is forgotten" );
		holder.DestroyImmediate();
		CircuitSystem.Prune();
		return took;
	}
}
