/// <summary>Manual reload of a controlled halt through the local tool RPC.</summary>
public static class CircuitChipManualRestartTests
{
	const string Source = "@persist Starts\n@outputs Out\nStarts++\nOut = Starts";

	public static string Run()
	{
		var check = new CircuitCheck();
		var player = Player.FindLocalPlayer();
		var caller = Connection.Local;
		check.True( player.IsValid() && caller is not null, "local player and caller available" );
		if ( !player.IsValid() || caller is null ) return check.Result();

		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		var savedRate = policy.CompilesPerSecond;
		var window = CircuitChipUploads.Compiles();
		var holder = new GameObject( player.GameObject, true, "circuit_test_manual_restart" );
		try
		{
			var tool = holder.AddComponent<CircuitChipTool>( false );
			var listener = rig.Circuit.Object( "circuit_test_manual_listener" ).AddComponent<CircuitTestListener>();
			var chip = rig.Chip( Source );
			var point = new ToolMode.SelectionPoint { GameObject = chip.GameObject, LocalTransform = new Transform() };
			var old = CircuitChipSystem.Machine( chip );
			check.True( old is not null && chip.Running && old.Owner == caller.Id, "owned chip started" );
			if ( old is null ) return check.Result();

			// Invalidate only a private program. Leave the cached program and host hooks alone.
			var code = CircuitChipCompiler.Compile( Source );
			check.True( code.Ok && code != old.Code, "private equivalent program" );
			if ( !code.Ok || code == old.Code ) return check.Result();
			old.Code = code;
			code.Current = null;
			var debt = old.Runtime.Quota;
			debt.OpsDebt = 7.0;
			debt.TimeDebt = 0.25;
			old.RunMain();
			check.True( old.Runtime.Halted && chip.Error.Contains( "Reload" ), "controlled reload halt" );

			window.Clear();
			policy.CompilesPerSecond = 1;
			var spent = CircuitChipSystem.Spent( caller.Id );
			listener.Cancel = true;
			tool.Reset( point );
			listener.Cancel = false;
			check.True( listener.Started == 1 && listener.Posted == 0 && window.Count( caller.Id ) == 0,
				"cancelled tool action consumes no admission and posts nothing" );
			check.True( CircuitChipSystem.Machine( chip ) == old && old.Runtime.Halted &&
				debt.OpsDebt == 7.0 && debt.TimeDebt == 0.25, "cancel preserves halt and both debts" );

			tool.Reset( point );
			var next = CircuitChipSystem.Machine( chip );
			check.True( next is not null && next != old && chip.Running && !next.Runtime.Halted &&
				string.IsNullOrEmpty( chip.Error ) && string.IsNullOrEmpty( tool.Refusal ), "manual reload recovers" );
			if ( next is null || next == old ) return check.Result();
			check.True( listener.Started == 2 && listener.Posted == 1 && window.Count( caller.Id ) == 1,
				"one caller admission and one completed action" );
			check.True( CircuitSystem.OwnerOf( chip ) == caller.Id && next.Owner == caller.Id, "actual owner retained" );
			var fresh = next.Runtime.Quota;
			check.True( fresh != debt && fresh.OpsDebt == 0 && fresh.TimeDebt == 0 && fresh.TickOps > 0,
				"manual reload starts a new quota with startup charged" );
			check.True( CircuitChipSystem.Spent( caller.Id ) >= spent + fresh.TickMs,
				"prior owner spend retained alongside startup" );
			check.Equal( 1.0, CircuitTestRig.Number( chip ), "one startup with fresh globals" );

			fresh.OpsDebt = 3.0;
			fresh.TimeDebt = 0.125;
			tool.Reset( point );
			check.Equal( "circuit.refuse.too_fast", tool.Refusal, "same-window restart refused" );
			check.True( CircuitChipSystem.Machine( chip ) == next && next.Runtime.Quota == fresh &&
				fresh.OpsDebt == 3.0 && fresh.TimeDebt == 0.125 && listener.Posted == 1 &&
				window.Count( caller.Id ) == 1, "refusal leaves machine, debts and admission intact" );
		}
		finally
		{
			policy.CompilesPerSecond = savedRate;
			window.Clear();
			holder.DestroyImmediate();
			rig.Dispose();
		}
		return check.Result();
	}
}
