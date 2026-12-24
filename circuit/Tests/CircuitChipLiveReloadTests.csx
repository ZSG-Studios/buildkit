/// <summary>
/// Simulated stale captures. A real reload is driven by ChipReload.ps1.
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
			OwnError( check, rig );
			NotPasted( check, rig );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void PendingReset( CircuitCheck check, CircuitChipTestRig rig, bool dispatchFirst )
	{
		const string source = "@outputs Out\nOut = 1\nevent tick() { Out++\nreset() }";
		var chip = rig.Chip( source );
		var machine = CircuitChipSystem.Machine( chip );
		check.True( machine is not null, "reset chip installed: " + chip.Error );
		if ( machine is null ) return;
		machine.Fire( "tick", null );
		var state = CircuitChipSystem.State();
		check.True( state.Resets.Contains( chip ), "reset() queued before reload" );
		machine.Code.Current = () => false;
		if ( dispatchFirst ) machine.RunMain();
		CircuitChipSystem.Think( chip, 0.015f );
		check.True( state.Resets.Contains( chip ) && !machine.Runtime.Halted, "reset kept, chip waits" );
		if ( !machine.Stale ) CircuitChipSystem.Invalidate();
		Recover( chip );
		check.True( !machine.Stale && !machine.Runtime.Halted && string.IsNullOrEmpty( chip.Error ), "recovered by itself" );
	}

	static void Probe( CircuitCheck check, CircuitChipTestRig rig, bool missing )
	{
		var chip = rig.Chip( Source );
		var machine = CircuitChipSystem.Machine( chip );
		check.True( machine is not null && chip.Running, "installed: " + chip.Error );
		if ( machine is null ) return;
		var runtime = machine.Runtime;
		var quota = runtime.Quota;
		machine.Fire( "tick", null );
		check.Equal( 2.0, CircuitTestRig.Number( chip ), "current tick publishes exactly once" );
		var code = machine.Code;
		if ( missing ) code.Current = null;
		else code.Current = () => { throw new Exception( "Lambda signature has changed." ); };
		runtime.Timers["armed"] = 3.0;
		machine.Fire( "tick", null );
		check.True( machine.Stale && !runtime.Halted && string.IsNullOrEmpty( chip.Error ), "waits without stopping" );
		check.Equal( 2.0, CircuitTestRig.Number( chip ), "nothing runs while it waits" );
		Recover( chip );
		check.True( CircuitChipSystem.Machine( chip ) == machine && machine.Runtime == runtime && runtime.Quota == quota &&
			!machine.Stale && machine.Code != code, "same runtime, new program" );
		check.Equal( 1.0, CircuitChipTestRig.Number( chip, "Starts" ), "@persist kept, no startup replay" );
		check.True( runtime.Timers.ContainsKey( "armed" ), "timers kept" );
		machine.Fire( "tick", null );
		check.Equal( 3.0, CircuitTestRig.Number( chip ), "runs again" );
	}

	// A program can put a reload's wording in an error of its own. That must stay its own problem.
	static void OwnError( CircuitCheck check, CircuitChipTestRig rig )
	{
		var loud = rig.Chip( "@outputs Out\nOut = 1" );
		var quiet = rig.Chip( "@outputs Out\nOut = 2" );
		var machine = CircuitChipSystem.Machine( loud );
		var other = CircuitChipSystem.Machine( quiet );
		check.True( machine is not null && other is not null, "both chips installed" );
		if ( machine is null || other is null ) return;
		var untouched = other.Code;
		for ( var run = 0; run < 3; run++ )
		{
			var code = CircuitChipCompiler.Compile( "@outputs Out\nOut = 1" );
			code.Main = frame => { throw new Exception( "Lambda signature has changed." ); };
			machine.Code = code;
			machine.RunMain();
			check.True( !other.Stale && other.Code == untouched && !other.Runtime.Halted, "the other chip is untouched" );
			Recover( loud );
		}

		check.True( machine.Runtime.Halted && loud.Error.Contains( "Runtime error" ), "then it stops with its own error" );
	}

	// A reload is not a paste, whether or not the program's layout still lines up.
	static void NotPasted( CircuitCheck check, CircuitChipTestRig rig )
	{
		var chip = rig.Chip( Source );
		var machine = CircuitChipSystem.Machine( chip );
		if ( machine is null ) { check.True( false, "installed: " + chip.Error ); return; }
		check.True( !machine.Runtime.Duped, "a placed chip is not duped" );
		CircuitChipSystem.Invalidate();
		Recover( chip );
		check.True( !CircuitChipSystem.Machine( chip ).Runtime.Duped, "still not duped after a reload" );
		var changed = CircuitChipCompiler.Compile( Source );
		changed.SiteCount++;
		CircuitChipSystem.Machine( chip ).Code = changed;
		CircuitChipSystem.Invalidate();
		Recover( chip );
		var next = CircuitChipSystem.Machine( chip );
		check.True( next is not null && next != machine && !next.Runtime.Duped, "nor when it has to start again" );
	}

	// One compile a tick: step until this chip's turn has come.
	static void Recover( CircuitChipComponent chip )
	{
		var policy = CircuitChipPolicy.Current();
		var rate = policy.CompilesPerSecond;
		policy.CompilesPerSecond = 0;
		try
		{
			for ( var i = 0; i < 64 && CircuitChipSystem.State().Stale.Contains( chip ); i++ ) CircuitChipSystem.Step( 0.015f );
		}
		finally { policy.CompilesPerSecond = rate; }
	}
}
