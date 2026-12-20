/// <summary>Four consecutive crowd turns on the host clock, including rollover of turn three.</summary>
public static class CircuitChipCrowdTurnTests
{
	// Same source as CircuitChipStartupQuotaTests and BuildkitScaleCrowdTests.BusyProgram(223, 8).
	const string BusySource = "@name CrowdBusy\n@persist N Made Offset\nevent tick() {\n"
		+ "if (Made == 0) {\nholoCreate(1)\nholoCreate(2)\nholoCreate(3)\nholoCreate(4)\n"
		+ "holoCreate(5)\nholoCreate(6)\nholoCreate(7)\nholoCreate(8)\nMade = 1\n}\n"
		+ "for (I = 1, 223) { N++ }\nOffset = 10 - Offset\n"
		+ "holoPos(1, entity():pos() + vec(0, 0, 10 + Offset))\n}";

	public static string Run()
	{
		var check = new CircuitCheck();
		var policy = CircuitChipPolicy.Current();
		check.True( CircuitClock.State().Override is null, "requires the real host clock" );
		check.Equal( 5f, policy.TimePerRunMs, "default run quota" );
		check.Equal( 500, policy.SoftOpsPerTick, "default soft limit" );
		check.Equal( 1200, policy.OpsPerTick, "default hard limit" );
		if ( check.Result() != "" ) return check.Result();

		var rig = new CircuitChipTestRig();
		try
		{
			var chip = rig.Chip( BusySource, new Vector3( 32, 16, 100 ) );
			var machine = CircuitChipSystem.Machine( chip );
			check.True( machine is not null, "install crowd chip " + chip.Error );
			if ( machine is null ) return check.Result();

			var runtime = machine.Runtime;
			var quota = runtime.Quota;
			var slots = new GameObject[8];
			// Guard 2, loop 1 + 223 * 2, offset 2, movement 8. Creation adds 8 * 11 + 1.
			const int steady = 459;
			const int first = steady + 89;
			for ( var turn = 1; turn <= 4; turn++ )
			{
				rig.Run( 1, 0.015f );
				var n = CircuitChipTestRig.Number( chip, "N" );
				var label = $"turn {turn} N={n} ops={quota.TickOps} ";
				check.True( !runtime.Halted && chip.Running, label + chip.Error );
				check.True( CircuitChipSystem.Machine( chip ) == machine && machine.Runtime == runtime, label + "same runtime" );
				check.Equal( CircuitSystem.State().Tick, machine.LastTurnTick, label + "served this step" );
				check.Equal( turn * 223.0, n, label + "increments" );
				check.Equal( 1.0, CircuitChipTestRig.Number( chip, "Made" ), label + "created once" );
				var offset = turn % 2 == 1 ? 10.0 : 0.0;
				check.Equal( offset, CircuitChipTestRig.Number( chip, "Offset" ), label + "movement phase" );
				var previous = turn == 1 ? 0 : turn == 2 ? first : steady;
				check.Equal( turn == 1 ? first : steady, quota.TickOps, label + "current charge" );
				check.Equal( previous, quota.LastTickOps, label + "previous charge" );
				check.Equal( previous, chip.Ops, label + "published charge" );
				check.Equal( turn == 2 ? 48.0 : turn == 3 ? 7.0 : 0.0, quota.OpsDebt, label + "soft debt" );
				check.Equal( 8, runtime.Holograms.Count, label + "hologram count" );
				if ( runtime.Halted ) return check.Result();

				for ( var i = 0; i < slots.Length; i++ )
				{
					var go = runtime.Holograms.Get( i + 1 );
					var live = go.IsValid() && !go.IsDestroyed && go.GetComponent<CircuitChipHologram>().IsValid();
					check.True( live, label + "live slot " + (i + 1) );
					if ( !live ) continue;
					check.True( (go.Flags & GameObjectFlags.NotNetworked) == 0 && go.NetworkMode != NetworkMode.Never, label + "networkable slot " + (i + 1) );
					if ( turn == 1 ) slots[i] = go;
					else check.True( slots[i] == go, label + "retained slot " + (i + 1) );
					if ( i == 0 ) check.Near( chip.WorldPosition + Vector3.Up * (float)(10 + offset), go.WorldPosition, 0.01f, label + "first hologram position" );
				}
				if ( check.Result() != "" ) return check.Result();
			}
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}
}
