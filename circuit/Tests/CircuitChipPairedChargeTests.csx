/// <summary>Compiled numeric for loops spend two separate ops before each increment.</summary>
public static class CircuitChipPairedChargeTests
{
	const string Program = "@persist N After\nevent tick() {\n"
		+ "for (I = 1, 80) {\nN++\n}\nAfter = 1\n}";
	const string Shifted = "@persist N After\nevent tick() {\nN = 7\n"
		+ "for (I = 1, 80) {\nN++\n}\nAfter = 1\n}";

	public static string Run()
	{
		var rig = new CircuitChipTestRig();
		var check = new CircuitCheck();
		try
		{
			// One op for the for statement. Each round charges admission, then its body.
			Probe( check, rig, "first admission", Program, 1, 0, 2, 0, 3 );
			Probe( check, rig, "first body", Program, 2, 0, 3, 0, 4 );
			Probe( check, rig, "third admission", Program, 5, 0, 6, 2, 4 );
			Probe( check, rig, "third body", Program, 6, 0, 7, 2, 4 );
			Probe( check, rig, "hard limit precedes elapsed check", Program, 63, 0, 64, 31, 4 );
			Probe( check, rig, "elapsed check at admission", Program, 1200, 0, 64, 31, 4 );
			Probe( check, rig, "elapsed check in the body", Shifted, 1200, 0, 64, 37, 5 );
			Probe( check, rig, "exactly five ms on the first check", Program, 1200, 64, 128, 63, 4 );

			// Repeat across a real checkpoint, with both odd and even headroom.
			Probe( check, rig, "last body after first clock", Program, 64, 64, 65, 31, 4 );
			Probe( check, rig, "next admission after first clock", Program, 65, 64, 66, 32, 4 );
			Probe( check, rig, "one before second clock", Program, 126, 64, 127, 62, 4 );
			Probe( check, rig, "hard cap on second clock", Program, 127, 64, 128, 63, 4 );
			Probe( check, rig, "descending fractional steps", Program.Replace( "1, 80", "40, 0.5, -0.5" ), 163, 163, 163, 80, 0 );
			Probe( check, rig, "decrement across checkpoints", Program.Replace( "N++", "N--" ), 162, 162, 162, -80, 0 );

			Probe( check, rig, "rounded step cannot bypass cap", Program.Replace( "1, 80", "1, 2, 0.00000000000000000001" ), 66, 64, 67, 32, 4 );
			check.Equal( -78.5, rig.NumOf( "local L = 1.5\nfor (I = 40, 0.5, -0.5) { L-- }\nR = L" ),
				"descending local decrement preserves fractions" );
			check.Equal( 9007199254740992.0, rig.NumOf( "R = 9007199254740992\nfor (I = 1, 80) { R++ }" ),
				"each increment rounds independently" );

			var shortProgram = Program.Replace( "1, 80", "1, 3" );
			Probe( check, rig, "completes exactly on the hard cap", shortProgram, 8, 8, 8, 3, 0 );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void Probe( CircuitCheck check, CircuitChipTestRig rig, string label, string source, int cap,
		int onTimeThrough, int charged, double increments, int line )
	{
		var chip = rig.Chip( source );
		var machine = CircuitChipSystem.Machine( chip );
		check.True( machine is not null, label + " compiles and installs: " + chip.Error );
		if ( machine is null ) return;

		var runtime = machine.Runtime;
		var priorPolicy = runtime.Policy;
		var clock = CircuitClock.State();
		var priorClock = clock.Override;
		try
		{
			// Only this runtime has the deliberately small hard caps.
			runtime.Policy = new CircuitChipPolicy { OpsPerTick = cap };
			check.Equal( 5f, runtime.Policy.TimePerRunMs, label + " stock elapsed limit" );
			check.Equal( 0, runtime.Quota.TickOps, label + " starts with no charged ops" );
			// Two slow runs before this one, so the first check over the limit stops the chip.
			runtime.Quota.SlowRuns = CircuitChipQuota.MaxSlowRuns - 1;
			var priorOps = runtime.OpsSinceMeasure;
			// Quota.Stop reads the clock before a successful event's memory check
			// can consume the counter. Observe that charge without changing clock values.
			var peakOps = priorOps;
			clock.Override = () =>
			{
				if ( runtime.OpsSinceMeasure > peakOps ) peakOps = runtime.OpsSinceMeasure;
				return runtime.Quota.TickOps == 0 ? 100.0
					: runtime.Quota.TickOps <= onTimeThrough ? 105.0 : 105.25;
			};
			machine.Fire( "tick", null );

			var stopped = line > 0;
			var reason = cap < charged ? $"Tick quota exceeded ({cap} ops)" : "Run time quota exceeded (5 ms)";
			check.Equal( stopped ? $"{reason} (at line {line})" : "", runtime.Error ?? "", label + " diagnostic" );
			check.Equal( stopped, runtime.Halted, label + " halted state" );
			check.Equal( charged, runtime.Quota.TickOps, label + " charged ops including the failed charge" );
			check.Equal( (long)charged, peakOps - priorOps, label + " ops recorded for memory measurement" );
			// These numeric programs retain no counted cells. Halts skip the check.
			var measured = !stopped && priorOps + charged >= CircuitChipMemory.MinOpsBetween;
			check.Equal( measured ? 0L : priorOps + charged, runtime.OpsSinceMeasure, label + " ops after memory check" );
			check.Equal( increments, CircuitChipTestRig.Number( chip, "N" ), label + " exact partial progress" );
			check.Equal( stopped ? 0.0 : 1.0, CircuitChipTestRig.Number( chip, "After" ), label + " trailing statement" );
		}
		finally
		{
			clock.Override = priorClock;
			runtime.Policy = priorPolicy;
		}
	}
}
