/// <summary>Each sweep visit charges one grouping check per distinct live source root.</summary>
public static class CircuitGroupingSweepTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var clock = CircuitClock.State();
		var previous = clock.Override;
		var now = CircuitClock.Now();
		try
		{
			clock.Override = () => now;
			var first = rig.Spawn( "gate.add", new Vector3( 0f, 1650f, 0f ) );
			var second = rig.Spawn( "gate.add", new Vector3( 60f, 1650f, 0f ) );
			var target = rig.Spawn( "gate.add", new Vector3( 120f, 1650f, 0f ) );
			check.Equal( null, rig.Wire( first, "Out", target, "A" ), "wire first source" );
			check.Equal( null, rig.Wire( first, "Out", target, "B" ), "wire the same source again" );
			check.Equal( 2, target.Wires.Count, "two incoming wires exercise deduplication" );
			check.Equal( 1, VerifyChecks( target ), "two live wires from one root charge one check" );

			check.Equal( null, CircuitWiring.Unlink( Connection.Local, target, "B" ), "remove the second wire" );
			check.Equal( 1, target.Wires.Count, "one incoming wire exercises the direct path" );
			check.Equal( 1, VerifyChecks( target ), "one live wire still charges one check" );

			check.Equal( null, rig.Wire( second, "Out", target, "B" ), "wire a second root" );
			check.Equal( 2, VerifyChecks( target ), "two distinct live roots each charge a check" );
			check.True( CircuitGrouping.HasPair( target.GameObject.Root, first.GameObject.Root, null ) &&
				CircuitGrouping.HasPair( target.GameObject.Root, second.GameObject.Root, null ), "both source roots remain grouped" );
			check.True( target.WireInto( "A" )?.IsLive == true && target.WireInto( "B" )?.IsLive == true,
				"both signal paths remain live after the sweeps" );
		}
		finally
		{
			clock.Override = previous;
			rig.Dispose();
		}

		return check.Result();
	}

	static int VerifyChecks( CircuitComponent target )
	{
		var state = CircuitSystem.State();
		var previous = state.GroupChecks;
		try
		{
			// Isolate this one visit from admission already spent by the fixture's wire edits.
			state.GroupChecks = 0;
			CircuitGrouping.Verify( target );
			return state.GroupChecks;
		}
		finally { state.GroupChecks = previous; }
	}
}
