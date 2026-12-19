/// <summary>
/// Comparison gates: each one's result below, at and above the other input.
/// </summary>
public static class CircuitComparisonGateTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			// expected results for A = 1, 2, 3 against B = 2
			Compare( rig, check, "gate.equal", false, true, false );
			Compare( rig, check, "gate.not_equal", true, false, true );
			Compare( rig, check, "gate.less", true, false, false );
			Compare( rig, check, "gate.less_equal", true, true, false );
			Compare( rig, check, "gate.greater", false, false, true );
			Compare( rig, check, "gate.greater_equal", false, true, true );

			var equal = rig.Spawn( "gate.equal" );
			check.True( CircuitTestRig.Bool( equal ), "equal is on for two unwired (zero) inputs" );
			check.Equal( CircuitType.Bool, equal.Output( "Out" ).Type, "comparisons output a Bool" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static void Compare( CircuitTestRig rig, CircuitCheck check, string id, bool below, bool at, bool above )
	{
		var gate = rig.Spawn( id );
		rig.Feed( gate, "B", 2.0 );
		rig.Feed( gate, "A", 1.0 );
		check.Equal( below, CircuitTestRig.Bool( gate ), $"{id} with A below B" );
		rig.Feed( gate, "A", 2.0 );
		check.Equal( at, CircuitTestRig.Bool( gate ), $"{id} with A equal to B" );
		rig.Feed( gate, "A", 3.0 );
		check.Equal( above, CircuitTestRig.Bool( gate ), $"{id} with A above B" );
	}
}
