/// <summary>
/// Memory gates: latch stores on the rising edge only, toggle flips per press, counter counts
/// edges by its Step setting, and every reset works.
/// </summary>
public static class CircuitMemoryGateTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var latch = rig.Spawn( "gate.latch" );
			rig.Feed( latch, "Data", 7.0 );
			check.Equal( 0.0, CircuitTestRig.Number( latch ), "latch ignores Data until Store" );
			rig.Feed( latch, "Store", true );
			check.Equal( 7.0, CircuitTestRig.Number( latch ), "latch stores on Store" );
			rig.Feed( latch, "Data", 9.0 );
			check.Equal( 7.0, CircuitTestRig.Number( latch ), "latch holds while Store stays on" );
			rig.Feed( latch, "Store", false );
			rig.Feed( latch, "Store", true );
			check.Equal( 9.0, CircuitTestRig.Number( latch ), "latch stores again on the next press" );
			rig.Feed( latch, "Reset", true );
			check.Equal( 0.0, CircuitTestRig.Number( latch ), "latch reset clears" );

			var toggle = rig.Spawn( "gate.toggle" );
			check.True( !CircuitTestRig.Bool( toggle ), "toggle starts off" );
			rig.Feed( toggle, "In", true );
			check.True( CircuitTestRig.Bool( toggle ), "first press turns it on" );
			rig.Feed( toggle, "In", false );
			check.True( CircuitTestRig.Bool( toggle ), "release keeps it on" );
			rig.Feed( toggle, "In", true );
			check.True( !CircuitTestRig.Bool( toggle ), "second press turns it off" );
			rig.Feed( toggle, "In", false );
			rig.Feed( toggle, "In", true );
			rig.Feed( toggle, "Reset", true );
			check.True( !CircuitTestRig.Bool( toggle ), "reset turns it off" );

			var counter = (CircuitCounterGate)rig.Spawn( "gate.counter" );
			for ( var i = 0; i < 3; i++ )
			{
				rig.Feed( counter, "Increment", true );
				rig.Feed( counter, "Increment", false );
			}

			check.Equal( 3.0, CircuitTestRig.Number( counter, "Count" ), "counts three presses" );
			rig.Feed( counter, "Increment", true );
			rig.Feed( counter, "Increment", true );
			check.Equal( 4.0, CircuitTestRig.Number( counter, "Count" ), "holding doesn't count again" );
			rig.Feed( counter, "Decrement", true );
			check.Equal( 3.0, CircuitTestRig.Number( counter, "Count" ), "decrement counts down" );
			counter.Step = 2.5f;
			rig.Feed( counter, "Decrement", false );
			rig.Feed( counter, "Decrement", true );
			check.Equal( 0.5, CircuitTestRig.Number( counter, "Count" ), "Step sets the amount" );
			rig.Feed( counter, "Reset", true );
			check.Equal( 0.0, CircuitTestRig.Number( counter, "Count" ), "reset clears the count" );
			rig.Feed( counter, "Increment", false );
			rig.Feed( counter, "Increment", true );
			check.Equal( 0.0, CircuitTestRig.Number( counter, "Count" ), "reset holds the count at 0" );

			counter.Step = 99999;
			check.Equal( 1000f, counter.Step, "Step is clamped" );
			counter.Step = float.NaN;
			check.Equal( 1f, counter.Step, "a bad Step falls back to 1" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
