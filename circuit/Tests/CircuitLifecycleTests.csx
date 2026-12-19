/// <summary>
/// Components joining and leaving: disabling detaches, enabling takes the current wired values,
/// and wires whose source or link is gone are pruned with their inputs reset.
/// </summary>
public static class CircuitLifecycleTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var state = CircuitSystem.State();
		try
		{
			var source = rig.Spawn( "gate.add" );
			var target = rig.Spawn( "gate.negate" );
			rig.Wire( source, "Out", target, "A" );
			rig.Feed( source, "A", 3.0 );
			check.Equal( -3.0, CircuitTestRig.Number( target ), "wired" );

			target.GameObject.Enabled = false;
			check.True( !state.Live.Contains( target ), "disabled components aren't live" );
			rig.Feed( source, "A", 4.0 );
			check.Equal( -3.0, CircuitTestRig.Number( target ), "a disabled component doesn't evaluate" );

			target.GameObject.Enabled = true;
			check.True( state.Live.Contains( target ), "enabled again it's live" );
			check.Equal( -4.0, CircuitTestRig.Number( target ), "and takes the current value at once" );
			rig.Feed( source, "A", 5.0 );
			check.Equal( -5.0, CircuitTestRig.Number( target ), "and follows again" );

			// A legacy wire whose pair is destroyed is pruned next tick (a data wire has no pair;
			// losing its source is covered below).
			var legacyWire = target.WireInto( "A" );
			var standIn = rig.Object( "circuit_test_legacy_pair" );
			legacyWire.Format = 0;
			legacyWire.Link = standIn;
			standIn.DestroyImmediate();
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			check.True( target.WireInto( "A" ) is null, "a legacy wire without its pair is pruned" );
			check.Equal( 0.0, target.Input( "A" ).Number, "its input resets" );
			check.Equal( 0.0, CircuitTestRig.Number( target ), "and the component re-evaluates" );

			// Destroying the source does the same.
			var second = rig.Spawn( "gate.add" );
			rig.Wire( second, "Out", target, "A" );
			rig.Feed( second, "A", 7.0 );
			check.Equal( -7.0, CircuitTestRig.Number( target ), "rewired" );
			second.GameObject.DestroyImmediate();
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			check.True( target.WireInto( "A" ) is null, "a wire from a destroyed source is pruned" );
			check.Equal( 0.0, CircuitTestRig.Number( target ), "and the input resets" );
			check.True( !state.Listeners.Keys.Any( x => !x.IsValid() ), "dead sources are forgotten" );
			check.True( !state.Live.Contains( second ), "a destroyed component isn't live" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
