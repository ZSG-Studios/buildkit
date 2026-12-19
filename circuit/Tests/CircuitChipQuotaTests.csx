/// <summary>
/// Chip quotas: an endless loop halts the chip with an error (shown on it) instead of stalling
/// the host, other chips and the next tick still run, the CPU-time quota and the soft (averaged)
/// quota halt too, deep recursion halts cleanly, and a reset brings a halted chip back.
/// </summary>
public static class CircuitChipQuotaTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			var other = rig.Chip( "@outputs Ticks\nevent tick() { Ticks++ }" );
			var started = DateTime.UtcNow;
			var endless = rig.Chip( "@outputs X\nwhile (1) { X++ }" );
			var took = (DateTime.UtcNow - started).TotalMilliseconds;
			check.True( CircuitChipTestRig.Error( endless ).Contains( "quota" ), "an endless loop halts: " + CircuitChipTestRig.Error( endless ) );
			check.True( CircuitChipTestRig.Error( endless ).Contains( "line 2" ), "the error says where" );
			check.True( took < 2000, "the host wasn't stalled (" + took + " ms)" );
			check.True( !endless.Running, "the chip shows it isn't running" );

			rig.Run( 2 );
			check.Equal( 2.0, CircuitTestRig.Number( other, "Ticks" ), "other chips keep running the next ticks" );

			var later = rig.Chip( "@outputs Ticks\nevent tick() { Ticks++\nif (Ticks > 2) { while (1) { } } }" );
			rig.Run( 2 );
			check.True( later.Running, "fine while it behaves" );
			rig.Run( 1 );
			check.True( !later.Running, "an endless loop in an event halts too" );
			rig.Run( 1 );
			check.Equal( 2.0, CircuitTestRig.Number( later, "Ticks" ), "a halted chip runs no more (and the halted run changes no output)" );

			CircuitChipSystem.Restart( endless );
			check.True( CircuitChipTestRig.Error( endless ).Contains( "quota" ), "a reset runs it again (and it halts again)" );

			// CPU time: a tiny time quota halts a heavy loop that is within the ops quota.
			policy.OpsPerTick = 100000000;
			policy.TimePerTickMs = 1;
			var heavy = rig.Chip( "@outputs X\nfor (I = 1, 1000000) { X += I }" );
			check.True( CircuitChipTestRig.Error( heavy ).Contains( "CPU" ), "the CPU quota halts: " + CircuitChipTestRig.Error( heavy ) );
			policy.Reset();

			// Soft quota: over the soft limit every tick builds debt until the burst runs out.
			policy.SoftOpsPerTick = 100;
			policy.TimePerTickMs = 1000;
			policy.SoftTimePerTickMs = 1000;
			policy.OpsBurst = 1000;
			var busy = rig.Chip( "@outputs X\nevent tick() { for (I = 1, 200) { X++ } }" );
			rig.Run( 3 );
			check.True( busy.Running, "a few busy ticks are allowed" );
			rig.Run( 30 );
			check.True( CircuitChipTestRig.Error( busy ).Contains( "Soft" ), "sustained overuse halts: " + CircuitChipTestRig.Error( busy ) );
			policy.Reset();

			var recursion = rig.Chip( "@outputs X\nfunction number f(N) { return f(N + 1) }\nX = f(1)" );
			check.True( !recursion.Running, "endless recursion halts: " + CircuitChipTestRig.Error( recursion ) );

			var deep = "@outputs X\n" + string.Concat( Enumerable.Repeat( "if (1) {\n", 40 ) ) + "X = 1\n" + new string( '}', 40 );
			check.True( CircuitChipTestRig.Errors( deep ).Contains( "deeply" ), "very deep blocks are refused when compiling" );

			check.True( CircuitChipTestRig.Errors( "X = \"" + new string( 'a', 10 ) + "\"" ).Length == 0, "sanity" );
			var big = rig.Chip( "@outputs X\nS = \"aaaaaaaaaaaaaaaa\"\nwhile (1) { S += S }" );
			check.True( CircuitChipTestRig.Error( big ).Contains( "String" ), "strings can't grow past the limit: " + CircuitChipTestRig.Error( big ) );

			check.True( endless.Ops >= 0 && other.Ops >= 0, "ops are published" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
