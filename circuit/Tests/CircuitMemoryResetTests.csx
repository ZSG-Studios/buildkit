/// <summary>Reset wins the evaluated batch and consumes held edges until fresh input.</summary>
public static class CircuitMemoryResetTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Latch( check, rig );
			Toggle( check, rig );
			Counter( check, rig );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void Latch( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = rig.Spawn( "gate.latch" );
		rig.Feed( gate, "Data", 7.0 );
		rig.Feed( gate, "Store", true );
		rig.Feed( gate, "Store", false );
		check.Equal( 7.0, CircuitTestRig.Number( gate ), "Latch is nonzero before reset" );

		rig.Feed( gate, "Data", 19.0 );
		gate.Accept( "Store", CircuitValue.Of( true ) );
		gate.Accept( "Reset", CircuitValue.Of( true ) );
		gate.RunEvaluate();
		check.Equal( 0.0, CircuitTestRig.Number( gate ), "Latch Reset wins over a simultaneous Store edge" );
		rig.Feed( gate, "Store", false );
		rig.Feed( gate, "Store", true );
		check.Equal( 0.0, CircuitTestRig.Number( gate ), "Latch consumes Store edges while Reset is held" );
		rig.Feed( gate, "Reset", false );
		check.Equal( 0.0, CircuitTestRig.Number( gate ), "Latch does not replay Store when Reset is released" );
		rig.Feed( gate, "Data", -23.5 );
		check.Equal( 0.0, CircuitTestRig.Number( gate ), "Latch ignores changed Data on the still-held Store" );
		rig.Feed( gate, "Store", false );
		rig.Feed( gate, "Store", true );
		check.Equal( -23.5, CircuitTestRig.Number( gate ), "Latch stores current Data on the next genuine edge" );
	}

	static void Toggle( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = rig.Spawn( "gate.toggle" );
		gate.Accept( "In", CircuitValue.Of( true ) );
		gate.Accept( "Reset", CircuitValue.Of( true ) );
		gate.RunEvaluate();
		check.True( !CircuitTestRig.Bool( gate ), "Toggle Reset prevents a simultaneous edge from turning it on" );
		rig.Feed( gate, "In", false );
		rig.Feed( gate, "In", true );
		check.True( !CircuitTestRig.Bool( gate ), "Toggle consumes edges while Reset is held" );
		rig.Feed( gate, "Reset", false );
		gate.RunEvaluate();
		check.True( !CircuitTestRig.Bool( gate ), "Toggle does not replay held In after Reset" );
		rig.Feed( gate, "In", false );
		rig.Feed( gate, "In", true );
		check.True( CircuitTestRig.Bool( gate ), "Toggle flips on the next genuine edge" );
	}

	static void Counter( CircuitCheck check, CircuitTestRig rig )
	{
		var gate = (CircuitCounterGate)rig.Spawn( "gate.counter" );
		gate.Step = 2.5f;
		rig.Feed( gate, "Increment", true );
		rig.Feed( gate, "Increment", false );
		check.Equal( 2.5, CircuitTestRig.Number( gate, "Count" ), "Counter is nonzero before reset" );

		gate.Accept( "Increment", CircuitValue.Of( true ) );
		gate.Accept( "Reset", CircuitValue.Of( true ) );
		gate.RunEvaluate();
		check.Equal( 0.0, CircuitTestRig.Number( gate, "Count" ), "Counter Reset wins over a simultaneous Increment edge" );
		rig.Feed( gate, "Increment", false );
		rig.Feed( gate, "Decrement", true );
		check.Equal( 0.0, CircuitTestRig.Number( gate, "Count" ), "Counter Reset suppresses a Decrement edge" );
		rig.Feed( gate, "Decrement", false );
		BothHigh( gate );
		check.Equal( 0.0, CircuitTestRig.Number( gate, "Count" ), "Counter consumes both edges during Reset" );
		rig.Feed( gate, "Reset", false );
		check.Equal( 0.0, CircuitTestRig.Number( gate, "Count" ), "Counter does not replay when Reset falls with both inputs held" );

		rig.Feed( gate, "Increment", false );
		rig.Feed( gate, "Increment", true );
		check.Equal( 2.5, CircuitTestRig.Number( gate, "Count" ), "first genuine Increment counts even with Decrement held" );
		rig.Feed( gate, "Increment", false );
		rig.Feed( gate, "Decrement", false );
		BothHigh( gate );
		check.Equal( 2.5, CircuitTestRig.Number( gate, "Count" ), "simultaneous Increment and Decrement cancel without resetting the count" );
		rig.Feed( gate, "Decrement", false );
		rig.Feed( gate, "Decrement", true );
		check.Equal( 0.0, CircuitTestRig.Number( gate, "Count" ), "next genuine Decrement counts even with Increment held" );
	}

	static void BothHigh( CircuitCounterGate gate )
	{
		gate.Accept( "Increment", CircuitValue.Of( true ) );
		gate.Accept( "Decrement", CircuitValue.Of( true ) );
		gate.RunEvaluate();
	}
}
