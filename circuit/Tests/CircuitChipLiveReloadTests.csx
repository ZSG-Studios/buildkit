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
			Forgotten( check, rig );
			StillPlaced( check, rig );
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

	// The host keeps nothing of a chip that is gone, however it went.
	static void Forgotten( CircuitCheck check, CircuitChipTestRig rig )
	{
		var state = CircuitChipSystem.State();
		var before = state.Placed.Count;
		for ( var round = 0; round < 3; round++ )
		{
			var running = rig.Chip( Source, default, false );
			var broken = rig.Chip( "Out = = 1", default, false );
			var undone = rig.Chip( Source, default, false );
			var asleep = new GameObject( false, "circuit_test_chip_asleep" );
			rig.Circuit.Keep( asleep );
			var never = asleep.AddComponent<CircuitChipComponent>();
			state.Fresh.Add( never );
			check.True( running.Running && state.Failed.Contains( broken ), "one chip runs and one failed" );
			check.Equal( before + 3, state.Placed.Count, "placed chips are remembered" );

			// An undo disables a chip first and destroys it later.
			undone.GameObject.Enabled = false;
			check.True( state.Placed.Contains( undone ), "a disabled chip still counts as placed" );
			state.Unpasted.Add( broken );
			foreach ( var chip in new[] { running, broken, undone, never } )
			{
				chip.GameObject.DestroyImmediate();
				check.True( !state.Machines.ContainsKey( chip ) && !state.Failed.Contains( chip ) && !state.Fresh.Contains( chip ) &&
					!state.Resets.Contains( chip ) && !state.Loads.Contains( chip ) && !state.Stale.Contains( chip ) &&
					!state.Placed.Contains( chip ) && !state.Unpasted.Contains( chip ), "a destroyed chip is in no list" );
			}
			check.Equal( before, state.Placed.Count, "the list is as long as before" );
		}
	}

	// Disabling a placed chip doesn't turn it into a pasted one after a reload.
	static void StillPlaced( CircuitCheck check, CircuitChipTestRig rig )
	{
		var state = CircuitChipSystem.State();
		var policy = CircuitChipPolicy.Current();
		var rate = policy.CompilesPerSecond;
		policy.CompilesPerSecond = 0;
		try
		{
			var chip = rig.Chip( "Out = = 1", default, false );
			chip.GameObject.Enabled = false;
			chip.GameObject.Enabled = true;
			for ( var i = 0; i < 64 && !state.Failed.Contains( chip ); i++ ) CircuitSystem.Step( 0.015f );
			check.True( state.Failed.Contains( chip ), "disabled and enabled again, it fails again" );
			chip.Source = Source;
			CircuitChipSystem.Invalidate();
			for ( var i = 0; i < 64 && CircuitChipSystem.Machine( chip ) is null; i++ ) CircuitSystem.Step( 0.015f );
			var machine = CircuitChipSystem.Machine( chip );
			check.True( machine is not null && !machine.Runtime.Duped, "tried again after a reload, it isn't a pasted chip" );
		}
		finally { policy.CompilesPerSecond = rate; }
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
