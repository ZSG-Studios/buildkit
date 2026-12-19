/// <summary>
/// CircuitSystem: only real changes re-evaluate, fan-out reaches every target, a feedback loop is
/// held to a few evaluations per tick and carries on next tick, and readouts follow the values.
/// </summary>
public static class CircuitSystemTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var state = CircuitSystem.State();
		try
		{
			var source = rig.Spawn( "gate.add" );
			var left = rig.Spawn( "gate.negate" );
			var right = rig.Spawn( "gate.abs" );
			var counter = rig.Spawn( "gate.counter" );
			check.True( state.Live.Contains( source ), "an enabled component is live" );

			rig.Wire( source, "Out", left, "A" );
			rig.Wire( source, "Out", right, "A" );
			rig.Feed( source, "A", -4.0 );
			check.Equal( 4.0, CircuitTestRig.Number( left ), "fan-out reaches the first target" );
			check.Equal( 4.0, CircuitTestRig.Number( right ), "fan-out reaches the second target" );

			// Change detection: the same value again evaluates the source but nothing downstream.
			CircuitSystem.Step( 0 );
			source.Accept( "A", CircuitValue.Of( -4.0 ) );
			CircuitSystem.MarkDirty( source );
			CircuitSystem.Flush();
			check.True( state.Evaluations.ContainsKey( source ), "the source evaluated" );
			check.True( !state.Evaluations.ContainsKey( left ) && !state.Evaluations.ContainsKey( right ), "unchanged output reaches nobody" );
			check.True( !source.Accept( "A", CircuitValue.Of( -4.0 ) ), "Accept reports no change for the same value" );
			check.True( source.Accept( "A", CircuitValue.Of( true ) ), "Accept converts and reports a change (-4 to 1)" );
			check.Equal( 1.0, source.Input( "A" ).Number, "a bool arrives at a number input as 1" );

			// Feedback loop: NOT wired into itself flips every evaluation.
			var policy = CircuitPolicy.Current();
			var not = rig.Spawn( "gate.not" );
			CircuitSystem.Step( 0 );
			check.True( rig.Wire( not, "Out", not, "A" ) is null, "a component can feed itself" );
			check.Equal( policy.MaxEvaluationsPerTick, state.Evaluations[not], "the loop stops at the per-tick limit" );
			check.True( state.Deferred.Contains( not ), "the rest waits for the next tick" );
			CircuitSystem.Step( 0 );
			check.Equal( policy.MaxEvaluationsPerTick, state.Evaluations[not], "it carries on next tick, still limited" );
			check.True( state.Deferred.Contains( not ), "and waits again" );
			rig.Feed( source, "B", 1.0 );
			check.Equal( -2.0, CircuitTestRig.Number( left ), "other components keep working beside a loop (A was set to 1)" );
			CircuitWiring.Unlink( Connection.Local, not, "A" );
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			check.True( !state.Deferred.Contains( not ), "unwiring the loop lets it settle" );

			// The overall work budget also defers.
			var work = policy.MaxWorkPerTick;
			try
			{
				policy.MaxWorkPerTick = 0;
				rig.Feed( source, "B", 2.0 );
				check.Equal( -2.0, CircuitTestRig.Number( left ), "no budget, no evaluation" );
				check.True( state.Deferred.Contains( source ), "held for next tick" );
				policy.MaxWorkPerTick = work;
				CircuitSystem.Step( 0 );
				check.Equal( -3.0, CircuitTestRig.Number( left ), "evaluated next tick" );
			}
			finally
			{
				policy.MaxWorkPerTick = work;
			}

			// Readouts: only a watched component is described, and only for its watcher.
			CircuitSystem.Watch( Connection.Local, left );
			for ( var i = 0; i < policy.ReadoutEveryTicks; i++ ) CircuitSystem.Step( 0 );
			check.Equal( left.Describe(), left.Readout, "readout matches the values" );
			check.True( left.Readout?.Contains( "Out = -3" ) == true, "readout lists the output" );
			check.True( string.IsNullOrEmpty( counter.Readout ), "an unwatched component gets no readout" );
			CircuitSystem.Watch( Connection.Local, null );
			check.Equal( 0, state.Watches.Count, "watching nothing ends the watch" );

			// Hooks drive the same system.
			check.True( state.Tick > 0, "ticks counted" );
			var before = state.Tick;
			CircuitSystem.TickIfDue();
			CircuitSystem.TickIfDue();
			check.True( state.Tick - before <= 1, "TickIfDue runs at most once per moment" );
		}
		finally
		{
			rig.Dispose();
		}

		check.True( state.Live.All( x => x.IsValid() ), "dead components are forgotten" );
		return check.Result();
	}
}
