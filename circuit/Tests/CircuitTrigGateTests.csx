/// <summary>
/// Trigonometry gates work in degrees, and the inverse functions clamp their input.
/// </summary>
public static class CircuitTrigGateTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Unary( rig, check, "gate.sin", 90, 1 );
			Unary( rig, check, "gate.sin", 30, 0.5 );
			Unary( rig, check, "gate.cos", 180, -1 );
			Unary( rig, check, "gate.cos", 60, 0.5 );
			Unary( rig, check, "gate.tan", 45, 1 );
			Unary( rig, check, "gate.asin", 1, 90 );
			Unary( rig, check, "gate.asin", 5, 90 );
			Unary( rig, check, "gate.acos", 0, 90 );
			Unary( rig, check, "gate.acos", -2, 180 );
			Unary( rig, check, "gate.atan", 1, 45 );

			var atan2 = rig.Spawn( "gate.atan2" );
			rig.Feed( atan2, "A", 1.0 );
			rig.Feed( atan2, "B", -1.0 );
			check.Near( 135, (float)CircuitTestRig.Number( atan2 ), 0.001f, "atan2 of (x -1, y 1) is 135°" );
			rig.Feed( atan2, "A", -1.0 );
			check.Near( -135, (float)CircuitTestRig.Number( atan2 ), 0.001f, "atan2 of (x -1, y -1) is -135°" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static void Unary( CircuitTestRig rig, CircuitCheck check, string id, double a, double expected )
	{
		var gate = rig.Spawn( id );
		rig.Feed( gate, "A", a );
		check.Near( (float)expected, (float)CircuitTestRig.Number( gate ), 0.0001f, $"{id}( {a} )" );
	}
}
