/// <summary>
/// Chip memory: functions that copy or build data cost ops in proportion to its size (array and
/// table clone, reverse, add, concat, keys, writes past an array's end, string joins and string
/// functions), too-long strings are refused before they are built, and a chip that keeps more
/// than MaxChipMemoryCells (a clone loop, a string hoard) halts with an error while other chips
/// and the next tick carry on. Shared arrays count once.
/// </summary>
public static class CircuitChipMemoryTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			// Size-proportional costs: the same program with a big and a small collection. The run
			// time quota is raised so a slow host can't halt these short programs.
			policy.TimePerRunMs = 1000;
			Costs( check, rig, "@persist A:array\nA[4096, number] = 1", "@persist A:array\nA[2, number] = 1", 4000 / 16, "writing past the end pays for the new entries" );
			Costs( check, rig, "@persist A:array B:array\nA[4096, number] = 1\nB = A:clone()", "@persist A:array\nA[4096, number] = 1", 4096 / 16, "array clone pays per entry" );
			Costs( check, rig, "@persist A:array B:array\nA[4096, number] = 1\nB = A:reverse()", "@persist A:array\nA[4096, number] = 1", 4096 / 16, "array reverse pays per entry" );
			Costs( check, rig, "@persist A:array B:array\nA[2048, number] = 1\nB = A:add(A)", "@persist A:array\nA[2048, number] = 1", 4096 / 16, "array add pays per entry" );
			Costs( check, rig, "@persist A:array S:string X:string\nA[100, number] = 1\nX = \"x\":repeat(100)\nS = A:concat(X)", "@persist A:array X:string\nA[100, number] = 1\nX = \"x\":repeat(100)", 9900 / 64, "concat pays per character" );
			Costs( check, rig, "@persist S:string R:string\nS = \"a\":repeat(8000)\nR = S + S", "@persist S:string R:string\nS = \"a\":repeat(8000)", 16000 / 64, "joining strings pays per character" );
			Costs( check, rig, "@persist S:string R:string\nS = \"a\":repeat(8000)\nR = S:upper()", "@persist S:string R:string\nS = \"a\":repeat(8000)", 8000 / 64, "string functions pay per character" );

			policy.OpsPerTick = 1000000;
			Costs( check, rig, "@persist T:table K:array\nfor (I = 1, 900) { T[I, number] = I }\nK = T:keys()", "@persist T:table\nfor (I = 1, 900) { T[I, number] = I }", 900 / 16, "table keys pays per entry" );
			Costs( check, rig, "@persist T:table C:table\nfor (I = 1, 2000) { T[I, number] = I }\nC = T:clone()", "@persist T:table\nfor (I = 1, 2000) { T[I, number] = I }", 2000 / 16, "table clone pays per entry" );
			policy.Reset();

			// Too-long strings are refused before they are built.
			var joined = rig.Chip( "@persist S:string\nA = array(1, 2, 3)\nS = A:concat(\"x\":repeat(10000))" );
			check.True( CircuitChipTestRig.Error( joined ).Contains( "String longer" ), "concat with a huge separator is refused: " + CircuitChipTestRig.Error( joined ) );
			var doubled = rig.Chip( "@persist S:string\nS = \"x\":repeat(10000)\nS = S + S" );
			check.True( CircuitChipTestRig.Error( doubled ).Contains( "String longer" ), "a join over the limit is refused: " + CircuitChipTestRig.Error( doubled ) );

			// A chip within the budget runs on, and shared arrays count once.
			policy.MaxChipMemoryCells = 20000;
			var shared = rig.Chip( "@persist T:table A:array\nif (first()) { runOnTick(1)\nA[1000, number] = 1\nfor (I = 1, 50) { T[I, array] = A } }" );
			rig.Run( 3 );
			var kept = CircuitChipTestRig.Runtime( shared ).Memory;
			check.True( shared.Running, "a chip within the memory budget runs: " + CircuitChipTestRig.Error( shared ) );
			check.True( kept >= 1050 && kept < 1200, "an array stored 50 times counts once: " + kept );

			// A clone loop keeping copies in a persisted table halts; the next tick still runs.
			policy.SoftOpsPerTick = 100000;
			var other = rig.Chip( "@outputs Ticks\nevent tick() { Ticks++ }" );
			var hoarder = rig.Chip( "@persist T:table Big:array N\nif (first()) { Big[1000, number] = 1 }\nevent tick() { for (I = 1, 5) { N++\nT[N, array] = Big:clone() } }" );
			rig.Run( 10 );
			check.True( !hoarder.Running, "a clone loop halts" );
			check.True( CircuitChipTestRig.Error( hoarder ).Contains( "Memory quota" ), "with a memory error: " + CircuitChipTestRig.Error( hoarder ) );
			check.True( CircuitChipTestRig.Number( hoarder, "N" ) <= 40, "before it kept much more than the budget: " + CircuitChipTestRig.Number( hoarder, "N" ) );
			var ticks = CircuitTestRig.Number( other, "Ticks" );
			rig.Run( 1 );
			check.Equal( ticks + 1, CircuitTestRig.Number( other, "Ticks" ), "other chips run the next tick" );

			// Hoarding strings halts too, even when each string is built from the same one.
			var strings = rig.Chip( "@persist A:array S:string\nif (first()) { S = \"x\":repeat(16000) }\nevent tick() { for (I = 1, 4) { A:pushString(S + I) } }" );
			rig.Run( 12 );
			check.True( CircuitChipTestRig.Error( strings ).Contains( "Memory quota" ), "a string hoard halts: " + CircuitChipTestRig.Error( strings ) );
			check.True( other.Running, "and the other chip still runs" );

			// The default budget is in force with the default policy.
			policy.Reset();
			check.True( policy.MaxChipMemoryCells > 0, "there is a default memory budget" );
			var big = rig.Chip( "@persist T:table Big:array N\nif (first()) { Big[4096, number] = 1 }\nevent tick() { for (I = 1, 6) { N++\nT[N, array] = Big:clone() } }" );
			rig.Run( 10 );
			check.True( CircuitChipTestRig.Error( big ).Contains( "Memory quota" ), "the default budget stops a clone loop: " + CircuitChipTestRig.Error( big ) );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	/// <summary>
	/// Checks that the first run of <paramref name="heavy"/> took at least <paramref name="min"/>
	/// more ops than that of <paramref name="light"/>, and that both ran without an error.
	/// </summary>
	static void Costs( CircuitCheck check, CircuitChipTestRig rig, string heavy, string light, int min, string what )
	{
		var a = rig.Chip( heavy );
		var b = rig.Chip( light );
		var extra = CircuitChipTestRig.Runtime( a ).Quota.TickOps - CircuitChipTestRig.Runtime( b ).Quota.TickOps;
		check.True( a.Running && b.Running, what + " (runs: '" + CircuitChipTestRig.Error( a ) + "' '" + CircuitChipTestRig.Error( b ) + "')" );
		check.True( extra >= min, what + ": " + extra + " extra ops, at least " + min + " expected" );
	}
}
