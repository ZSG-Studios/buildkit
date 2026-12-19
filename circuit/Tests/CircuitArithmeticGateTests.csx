/// <summary>
/// Arithmetic gates: each one's result for ordinary and edge inputs.
/// </summary>
public static class CircuitArithmeticGateTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Binary( rig, check, "gate.add", 2, 3, 5 );
			Binary( rig, check, "gate.add", -1.5, 0.25, -1.25 );
			Binary( rig, check, "gate.subtract", 2, 3, -1 );
			Binary( rig, check, "gate.multiply", -4, 2.5, -10 );
			Binary( rig, check, "gate.divide", 7, 2, 3.5 );
			Binary( rig, check, "gate.divide", 7, 0, 0 );
			Binary( rig, check, "gate.modulo", 7, 3, 1 );
			Binary( rig, check, "gate.modulo", -1, 3, 2 );
			Binary( rig, check, "gate.modulo", 5, 0, 0 );
			Binary( rig, check, "gate.power", 2, 10, 1024 );
			Binary( rig, check, "gate.power", -8, 0.5, 0 );
			Binary( rig, check, "gate.min", 4, -2, -2 );
			Binary( rig, check, "gate.max", 4, -2, 4 );
			Unary( rig, check, "gate.negate", 3, -3 );
			Unary( rig, check, "gate.abs", -3.5, 3.5 );
			Unary( rig, check, "gate.floor", -1.5, -2 );
			Unary( rig, check, "gate.ceil", 1.2, 2 );
			Unary( rig, check, "gate.round", 2.5, 3 );
			Unary( rig, check, "gate.round", -2.5, -3 );
			Unary( rig, check, "gate.round", 2.4, 2 );
			Unary( rig, check, "gate.sqrt", 16, 4 );
			Unary( rig, check, "gate.sqrt", -4, 0 );

			var clamp = rig.Spawn( "gate.clamp" );
			rig.Feed( clamp, "Min", 0.0 );
			rig.Feed( clamp, "Max", 10.0 );
			rig.Feed( clamp, "Value", 15.0 );
			check.Equal( 10.0, CircuitTestRig.Number( clamp ), "clamp caps at Max" );
			rig.Feed( clamp, "Value", -5.0 );
			check.Equal( 0.0, CircuitTestRig.Number( clamp ), "clamp floors at Min" );
			rig.Feed( clamp, "Value", 5.0 );
			check.Equal( 5.0, CircuitTestRig.Number( clamp ), "clamp passes values in range" );
			rig.Feed( clamp, "Min", 20.0 );
			check.Equal( 20.0, CircuitTestRig.Number( clamp ), "Min above Max gives Min" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static void Binary( CircuitTestRig rig, CircuitCheck check, string id, double a, double b, double expected )
	{
		var gate = rig.Spawn( id );
		rig.Feed( gate, "A", a );
		rig.Feed( gate, "B", b );
		check.Near( (float)expected, (float)CircuitTestRig.Number( gate ), 0.0001f, $"{id}( {a}, {b} )" );
	}

	static void Unary( CircuitTestRig rig, CircuitCheck check, string id, double a, double expected )
	{
		var gate = rig.Spawn( id );
		rig.Feed( gate, "A", a );
		check.Near( (float)expected, (float)CircuitTestRig.Number( gate ), 0.0001f, $"{id}( {a} )" );
	}
}
