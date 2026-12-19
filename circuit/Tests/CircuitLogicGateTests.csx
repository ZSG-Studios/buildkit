/// <summary>
/// Logic gates: every gate's full truth table, and that numbers drive Bool inputs.
/// </summary>
public static class CircuitLogicGateTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			// expected Out for (A, B) = (off, off), (off, on), (on, off), (on, on)
			Table( rig, check, "gate.and", false, false, false, true );
			Table( rig, check, "gate.or", false, true, true, true );
			Table( rig, check, "gate.xor", false, true, true, false );
			Table( rig, check, "gate.nand", true, true, true, false );
			Table( rig, check, "gate.nor", true, false, false, false );
			Table( rig, check, "gate.xnor", true, false, false, true );

			var not = rig.Spawn( "gate.not" );
			check.True( CircuitTestRig.Bool( not ), "NOT of an unwired input is on" );
			rig.Feed( not, "A", true );
			check.True( !CircuitTestRig.Bool( not ), "NOT of on is off" );
			rig.Feed( not, "A", 0.0 );
			check.True( CircuitTestRig.Bool( not ), "a zero number counts as off" );
			rig.Feed( not, "A", 5.0 );
			check.True( !CircuitTestRig.Bool( not ), "a non-zero number counts as on" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static void Table( CircuitTestRig rig, CircuitCheck check, string id, bool offOff, bool offOn, bool onOff, bool onOn )
	{
		var gate = rig.Spawn( id );
		var expected = new[] { offOff, offOn, onOff, onOn };
		for ( var i = 0; i < 4; i++ )
		{
			var a = i >= 2;
			var b = i % 2 == 1;
			rig.Feed( gate, "A", a );
			rig.Feed( gate, "B", b );
			check.Equal( expected[i], CircuitTestRig.Bool( gate ), $"{id}( {a}, {b} )" );
		}
	}
}
