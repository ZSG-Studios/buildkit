/// <summary>Slot selection, signed numeric updates and exact per-iteration charges.</summary>
public static class CircuitChipIncrementTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			var prefix = "@persist Total Result\nTotal = 1.5\nlocal L = 20\nfor (I = 1, ";
			var suffix = ") { Total++\nL-- }\nResult = L";
			var baseline = rig.Chip( prefix + "0" + suffix );
			var counted = rig.Chip( prefix + "7" + suffix );
			check.True( baseline.Running && counted.Running, "both loop programs run" );
			if ( !baseline.Running || !counted.Running ) return check.Result();

			check.Equal( 8.5, CircuitChipTestRig.Number( counted, "Total" ), "global increments preserve fractions" );
			check.Equal( 13.0, CircuitChipTestRig.Number( counted, "Result" ), "local decrements update the current frame" );
			var extra = CircuitChipTestRig.Runtime( counted ).Quota.TickOps - CircuitChipTestRig.Runtime( baseline ).Quota.TickOps;
			check.Equal( 21, extra, "seven iterations each charge one loop op and two statement ops" );

			check.Equal( 11.0, rig.NumOf( "I = 10\nfor (I = 1, 1) { I++\nR = I }\nI--\nR += I" ),
				"the loop variable shadows the global only inside the loop" );
			check.True( CircuitChipCompiler.Compile( "@inputs A\nA++" ).Diagnostics.Any( x => x.Message.Contains( "inputs can't be assigned" ) ), "inputs remain read-only" );
			check.True( CircuitChipCompiler.Compile( "@persist S:string\nS--" ).Diagnostics.Any( x => x.Message.Contains( "needs a number" ) ), "strings cannot decrement" );
			check.True( CircuitChipCompiler.Compile( "Unknown++" ).Diagnostics.Any( x => x.Message.Contains( "doesn't exist yet" ) ), "increment cannot declare a variable" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
