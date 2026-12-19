/// <summary>
/// Selection gates: if picks by its condition, select picks by a rounded index and gives 0 out of range.
/// </summary>
public static class CircuitSelectionGateTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var choose = rig.Spawn( "gate.if" );
			rig.Feed( choose, "Then", 1.0 );
			rig.Feed( choose, "Else", 2.0 );
			check.Equal( 2.0, CircuitTestRig.Number( choose ), "if gives Else while off" );
			rig.Feed( choose, "Condition", true );
			check.Equal( 1.0, CircuitTestRig.Number( choose ), "if gives Then while on" );
			rig.Feed( choose, "Then", 5.0 );
			check.Equal( 5.0, CircuitTestRig.Number( choose ), "if follows the picked input" );

			var select = rig.Spawn( "gate.select" );
			rig.Feed( select, "A", 10.0 );
			rig.Feed( select, "B", 20.0 );
			rig.Feed( select, "C", 30.0 );
			rig.Feed( select, "D", 40.0 );
			check.Equal( 0.0, CircuitTestRig.Number( select ), "index 0 gives 0" );
			for ( var i = 1; i <= 4; i++ )
			{
				rig.Feed( select, "Index", (double)i );
				check.Equal( i * 10.0, CircuitTestRig.Number( select ), $"index {i}" );
			}

			rig.Feed( select, "Index", 1.6 );
			check.Equal( 20.0, CircuitTestRig.Number( select ), "index is rounded" );
			rig.Feed( select, "Index", 5.0 );
			check.Equal( 0.0, CircuitTestRig.Number( select ), "index past the end gives 0" );
			rig.Feed( select, "Index", -1.0 );
			check.Equal( 0.0, CircuitTestRig.Number( select ), "negative index gives 0" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
