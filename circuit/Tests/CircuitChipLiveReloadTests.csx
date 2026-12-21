/// <summary>
/// Simulated stale captures on private programs. Native hotload is a separate check.
/// </summary>
public static class CircuitChipLiveReloadTests
{
	const string Source = "@persist Starts\n@outputs Out\nStarts++\nOut = Starts\n"
		+ "event tick() { Out++ }\nevent chat(Speaker:entity, Text:string, Team:number) { Out++ }";

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		try
		{
			Probe( check, rig, false );
			Probe( check, rig, true );
			PendingReset( check, rig, false );
			PendingReset( check, rig, true );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void PendingReset( CircuitCheck check, CircuitChipTestRig rig, bool dispatchFirst )
	{
		const string source = "@outputs Out\nOut = 1\nevent tick() { Out++\nreset() }";
		var chip = rig.Chip( source );
		var machine = CircuitChipSystem.Machine( chip );
		var code = CircuitChipCompiler.Compile( source );
		check.True( machine is not null && code.Ok && code != machine.Code, "private reset program: " + chip.Error );
		if ( machine is null || !code.Ok || code == machine.Code ) return;
		machine.Code = code;
		machine.Fire( "tick", null );
		var state = CircuitChipSystem.State();
		check.True( state.Resets.Contains( chip ) && !machine.Runtime.Halted, "reset() queued before reload" );
		check.Equal( 2.0, CircuitTestRig.Number( chip ), "pre-reset output" );
		var probes = 0;
		code.Current = () => { probes++; return false; };
		var quota = machine.Runtime.Quota;
		var charged = quota.TickOps;
		var compiles = state.Compiles;
		if ( dispatchFirst ) machine.RunMain();
		CircuitChipSystem.Think( chip, 0.015f );
		check.True( !state.Resets.Contains( chip ), "obsolete reset discarded without waiting for admission" );
		check.True( machine.Runtime.Halted && chip.Error.Contains( "Reload" ) && chip.Error.Length <= 80,
			"reset guard gives a visible recovery action" );
		if ( machine.Runtime.Halted ) CircuitChipSystem.Think( chip, 0.015f );
		check.Equal( 1, probes, "no second probe after halt" );
		check.True( CircuitChipSystem.Machine( chip ) == machine && machine.Runtime.Quota == quota &&
			quota.TickOps == charged && state.Compiles == compiles, "no replacement, replay or quota change" );
		check.Equal( 2.0, CircuitTestRig.Number( chip ), "queued reset did not publish startup output" );
	}

	static void Probe( CircuitCheck check, CircuitChipTestRig rig, bool missing )
	{
		var chip = rig.Chip( Source );
		var machine = CircuitChipSystem.Machine( chip );
		check.True( machine is not null && chip.Running, "installed: " + chip.Error );
		if ( machine is null ) return;
		var runtime = machine.Runtime;
		machine.Fire( "tick", null );
		check.Equal( 2.0, CircuitTestRig.Number( chip ), "current tick publishes exactly once" );

		// Never change the host cache or another machine sharing the same source.
		var code = CircuitChipCompiler.Compile( Source );
		check.True( code.Ok && code != machine.Code, "private equivalent program" );
		if ( !code.Ok || code == machine.Code ) return;
		machine.Code = code;
		var probes = 0;
		if ( missing ) code.Current = null;
		else code.Current = () =>
		{
			probes++;
			throw new Exception( "The script closure is no longer current. Register a new callback after changing code, bindings or input layout." );
		};
		runtime.Timers["armed"] = 3.0;
		var quota = runtime.Quota;
		var charged = quota.TickOps;
		quota.OpsDebt = 7.0;
		quota.TimeDebt = 0.25;
		var compiles = CircuitChipSystem.State().Compiles;
		if ( missing ) machine.RunMain();
		else machine.Fire( "tick", null );
		check.True( runtime.Halted && chip.Error.Contains( "Reload" ), "controlled stop with actionable error" );
		check.True( !machine.Chat( null, "ignored" ) && !machine.RunMain(), "stopped chip ignores chat and main" );
		machine.Fire( "tick", null );
		check.Equal( missing ? 0 : 1, probes, "no retry" );
		check.Equal( compiles, CircuitChipSystem.State().Compiles, "no automatic compilation" );
		check.Equal( 1.0, CircuitChipTestRig.Number( chip, "Starts" ), "no startup replay" );
		check.Equal( 2.0, CircuitTestRig.Number( chip, "Out" ), "no event mutation" );
		check.Equal( 2.0, CircuitTestRig.Number( chip ), "last published output retained" );
		check.True( quota == runtime.Quota && charged == quota.TickOps && quota.OpsDebt == 7.0 &&
			quota.TimeDebt == 0.25, "no quota changes" );
		check.True( runtime.Timers.Count == 0 && !machine.WantsTurn, "normal halt cleanup" );

		CircuitChipSystem.Restart( chip );
		var next = CircuitChipSystem.Machine( chip );
		check.True( next is not null && next != machine && !next.Runtime.Halted &&
			string.IsNullOrEmpty( chip.Error ), "explicit reset recovers" );
		check.Equal( 1.0, CircuitTestRig.Number( chip ), "one fresh startup after reset" );
	}
}
