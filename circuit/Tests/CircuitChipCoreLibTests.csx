/// <summary>
/// The core library: first(), duped(), inputClk(), exit(), error(), reset(), the ops counters,
/// cpuUsage/perf and toString in all its forms.
/// </summary>
public static class CircuitChipCoreLibTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			var counter = rig.Chip( "@inputs A\n@persist Firsts Runs Clocked\nRuns++\nif (first()) { Firsts++ }\nif (inputClk()) { Clocked++ }" );
			rig.Circuit.Feed( counter, "A", 1.0 );
			check.Equal( 2.0, CircuitChipTestRig.Number( counter, "Runs" ), "an input change runs the chip" );
			check.Equal( 1.0, CircuitChipTestRig.Number( counter, "Firsts" ), "first() only on the first run" );
			check.Equal( 1.0, CircuitChipTestRig.Number( counter, "Clocked" ), "inputClk() on input runs" );
			check.Equal( 0.0, rig.Num( "duped()" ), "a placed chip isn't duped" );

			check.Equal( 1.0, rig.NumOf( "R = 1\nexit()\nR = 2" ), "exit() ends the run" );
			var failed = rig.Chip( "@persist R\nerror(\"boom\")\nR = 2" );
			check.True( CircuitChipTestRig.Error( failed ).Contains( "boom" ), "error() halts with the message" );
			check.True( !failed.Running, "and the chip stops" );

			var reset = rig.Chip( "@persist Runs\nRuns++\nif (Runs == 2) { reset() }\nif (first()) { interval(20) }\nif (clk()) { interval(20) }" );
			rig.Run( 1, 0.02f );
			check.Equal( 2.0, CircuitChipTestRig.Number( reset, "Runs" ), "runs up to reset()" );
			rig.Run( 1, 0.02f );
			check.Equal( 1.0, CircuitChipTestRig.Number( reset, "Runs" ), "reset() restarts with fresh persists" );

			check.True( rig.Num( "ops()" ) > 0, "ops counts" );
			check.Equal( (double)CircuitChipPolicy.Current().OpsPerTick, rig.Num( "maxOps()" ), "maxOps" );
			check.Equal( (double)CircuitChipPolicy.Current().SoftOpsPerTick, rig.Num( "softOps()" ), "softOps" );
			check.True( rig.Num( "opsLeft()" ) < CircuitChipPolicy.Current().OpsPerTick, "opsLeft" );
			check.True( rig.Num( "cpuUsage()" ) >= 0, "cpuUsage" );
			check.Equal( 1.0, rig.Num( "perf()" ), "perf() is true for a small chip" );

			check.Equal( "1.5", rig.Str( "toString(1.5)" ), "toString(number)" );
			check.Equal( "x", rig.Str( "toString(\"x\")" ), "toString(string)" );
			check.Equal( "1.5", rig.Str( "(1.5):toString()" ), "number:toString()" );
			check.True( rig.Str( "toString(vec(1, 2, 3))" ).Contains( "2" ), "toString(vector)" );
			check.True( rig.Str( "vec(1, 2, 3):toString()" ).Contains( "3" ), "vector:toString()" );
			check.True( rig.Str( "toString(ang(1, 2, 3))" ).Contains( "2" ), "toString(angle)" );
			check.True( rig.Str( "ang(1, 2, 3):toString()" ).Contains( "3" ), "angle:toString()" );
			check.True( rig.Str( "toString(entity())" ).Length > 0, "toString(entity)" );
			check.True( rig.Str( "entity():toString()" ).Length > 0, "entity:toString()" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
