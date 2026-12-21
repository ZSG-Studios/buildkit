/// <summary>Compiled numeric loops, independent of chip admission and the live host policy.</summary>
public static class CircuitChipIterationFlowTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		// A literal bound costs no ops. The for statement costs one, then one per
		// admitted round plus one for every simple statement actually reached.
		Probe( check, "empty range", "for (I = 2, 1) { R++ }", 0, 1 );
		Probe( check, "zero step", "for (I = 1, 3, 0) { R++ }", 0, 1 );
		Probe( check, "inclusive equal bounds", "for (I = 3, 3) { R++ }", 1, 3 );
		Probe( check, "continue skips the tail", "for (I = 1, 3) { R++\ncontinue\nR-- }", 3, 10 );
		Probe( check, "break exits only the loop", "for (I = 1, 4) { R++\nbreak\nR++ }\nR--", 0, 5 );
		Probe( check, "local decrement", "local L = 5\nfor (I = 1, 2) { L-- }\nR = L", 3, 7 );

		Probe( check, "fractional descent", "for (I = 2, 1, -0.5) { R += I }", 4.5, -1 );
		Probe( check, "bounds evaluated once in order",
			"function number markbound(X) { R = R * 10 + X\nreturn X }\nfor (I = markbound(1), markbound(3), markbound(2)) { R++ }", 134, -1 );
		Probe( check, "index mutation does not change the induction variable",
			"for (I = 1, 3) { I++\nR = R * 10 + I }", 234, -1 );
		Probe( check, "return escapes nested loops",
			"function number pickvalue() { for (I = 3, 1, -1) { for (J = 1, 2) { if (J == 1) { continue } return I * 10 + J } } return 0 }\nR = pickvalue()", 32, -1 );

		// The outer index is read only in the inner upper bound. Three inner
		// statements and six visits cost 1 + 3 + 3 + 6 + 6 ops overall.
		Probe( check, "outer index used only by a nested bound",
			"for (Row = 1, 3) { for (Cell = 1, Row) { R++ } }", 6, 19 );
		Probe( check, "case-distinct local and index keep separate slots",
			"local ROW = 9\nfor (Row = 1, 2) { R = ROW * 10 + Row }", 92, -1 );

		// The inner start sees the outer Row. The body shadows it, then the outer
		// value is visible again, producing the digit groups 1231 and 232.
		Probe( check, "same-name nested index starts from and restores the enclosing slot",
			"for (Row = 1, 2) { for (Row = Row, 3) { R = R * 10 + Row }\nR = R * 10 + Row }", 1231232, -1 );

		// A failed Spend counts the attempted op, records its statement and prevents mutation.
		Probe( check, "first round still reports the loop", "for (I = 1, 3) {\nR++\n}", 0, 2, 1, 2 );
		Probe( check, "fail before first increment", "for (I = 1, 3) {\nR++\n}", 0, 3, 2, 3 );
		Probe( check, "next round retains the update location", "for (I = 1, 3) {\nR++\n}", 1, 4, 3, 3 );
		Probe( check, "fail before second increment", "for (I = 1, 3) {\nR++\n}", 1, 5, 4, 3 );
		Probe( check, "fail on break", "for (I = 1, 3) {\nR++\nbreak\n}", 1, 4, 3, 4 );
		Probe( check, "fail on continue", "for (I = 1, 3) {\nR++\ncontinue\n}", 1, 4, 3, 4 );
		return check.Result();
	}

	static void Probe( CircuitCheck check, string name, string statements, double expected, int ops, int limit = 0, int line = 0 )
	{
		var code = CircuitChipCompiler.Compile( "@persist R\n" + statements );
		check.True( code.Ok, name + " compiles: " + string.Join( ", ", code.Diagnostics.Select( x => x.Message ) ) );
		if ( !code.Ok ) return;

		// Pure arithmetic needs only the initialized globals and the compiled main frame.
		var runtime = new CircuitChipMachine( null, code ).Runtime;
		if ( limit > 0 ) runtime.Policy = new CircuitChipPolicy { OpsPerTick = limit };
		var frame = CircuitChipFrame.For( runtime, code.MainSlots );
		string reason = null;
		runtime.Quota.Start();
		try
		{
			code.Main( frame );
		}
		catch ( CircuitChipStop stop )
		{
			reason = stop.Reason;
		}
		finally
		{
			runtime.Quota.Stop();
		}

		if ( limit == 0 ) check.True( reason is null, name + " completes: " + reason );
		else check.Equal( $"Tick quota exceeded ({limit} ops) (at line {line})", reason, name + " diagnostic" );
		check.Equal( expected, runtime.Globals[code.Global( "R" ).Slot], name + " result" );
		if ( ops >= 0 ) check.Equal( ops, runtime.Quota.TickOps, name + " charged ops" );
	}
}
