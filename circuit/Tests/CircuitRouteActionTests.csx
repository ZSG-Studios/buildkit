/// <summary>Host paint validation, per-wire colour sync, and targeted undo.</summary>
public static class CircuitRouteActionTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var source = rig.Spawn( "gate.add", new Vector3( 0, 0, 600 ) );
			var target = rig.Spawn( "gate.add", new Vector3( 40, 0, 600 ) );
			check.True( rig.Wire( source, "Out", target, "B" ) is null, "legacy request makes a default wire" );
			check.Equal( "", target.WirePaints ?? "", "default wires use legacy sync" );
			var first = Link( source, target, "A", 11901, 5 );
			check.True( first.Ok && first.New && first.Object.IsValid(), "a painted link makes an undo token" );
			var wire = target.WireInto( "A" );
			check.Equal( 5, wire?.Route?.Paint ?? -1, "the straight wire saves its paint" );
			CheckPaints( check, source, target, "0", "5" );
			check.Equal( source.GameObject.Id.ToString(), target.WireSources, "legacy source list stays distinct" );
			rig.Feed( source, "A", 3.0 );
			// A spent tick budget keeps the part queued for a later tick, so wait for it, within a limit.
			Wait( rig, () => CircuitTestRig.Number( target ) == 6, Ticks );
			check.Equal( 6.0, CircuitTestRig.Number( target ), "painted and default wires both carry signals" );

			var snapshot = target.WirePaints;
			foreach ( var paint in new[] { -1, 10 } )
			{
				var group = paint == -1 ? 11902 : 11903;
				var invalid = Link( source, target, "A", group, paint );
				check.Equal( "circuit.refuse.paint", invalid.Reason, $"host refuses paint {paint}" );
				check.True( !invalid.Object.IsValid() && CircuitSystem.State().UndoTokens.TokenFor( Connection.Local.Id, group ) is null,
					"refusal creates no undo token" );
				check.True( target.WireInto( "A" ) == wire && target.WirePaints == snapshot,
					"refusal preserves the existing wire and published paint" );
			}

			var current = Link( source, target, "A", 11904, 9 );
			check.True( current.Ok && current.New && current.Object.IsValid(), "black replacement makes its own token" );
			if ( !first.Object.IsValid() || !current.Object.IsValid() ) return check.Result();
			var replacement = target.WireInto( "A" );
			Undo( first.Object );
			check.True( replacement is not null && target.WireInto( "A" ) == replacement,
				"undoing the old click preserves the replacement" );
			CheckPaints( check, source, target, "0", "9" );
			check.True( Link( source, target, "B", 11905, 1 ).Ok, "red can coexist with black from the same source" );
			CheckPaints( check, source, target, "1", "9" );
			check.True( rig.Wire( source, "Out", target, "B" ) is null, "legacy replacement restores default paint" );
			CheckPaints( check, source, target, "0", "9" );
			Undo( current.Object );
			check.True( target.WireInto( "A" ) is null && target.WireInto( "B" ) is not null,
				"undo removes only the painted wire" );
			check.Equal( "", target.WirePaints ?? "", "undoing the last painted wire returns to legacy sync" );
			check.Equal( 0.0, target.Input( "A" )?.Number ?? double.NaN, "undo resets A immediately" );
			check.Equal( 3.0, target.Input( "B" )?.Number ?? double.NaN, "undo preserves the signal on B" );
			// Replacing A and restyling B can spend this tick's four evaluations before undo.
			Wait( rig, () => CircuitTestRig.Number( target ) == 3, Ticks );
			check.Equal( 3.0, CircuitTestRig.Number( target ), "a later host step publishes the remaining input" );			check.Equal( null, CircuitWiring.Unlink( Connection.Local, target, "B" ), "remaining wire unlinks" );
			check.Equal( "", target.WireSources ?? "", "unlink clears the last source" );
			check.Equal( "", target.WirePaints ?? "", "unlink leaves no paint record" );
		}
		finally { rig.Dispose(); }
		Starved( check );		return check.Result();
	}

	// Ticks a signal may take on a busy or cold host: far more than it needs, so only a lost one fails.
	const int Ticks = 20;

	static void Wait( CircuitTestRig rig, Func<bool> done, int ticks )
	{
		for ( var i = 0; i < ticks && !done(); i++ ) rig.Run( 1, 0 );
	}

	// With no time to spare a tick runs one evaluation; every signal must still arrive, none dropped.
	static void Starved( CircuitCheck check )
	{
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		var perTick = policy.MaxWorkMsPerTick;
		var between = policy.MaxWorkMsBetweenSteps;
		try
		{
			var source = rig.Spawn( "gate.add", new Vector3( 0, 80, 600 ) );
			var targets = new List<CircuitComponent>();
			for ( var i = 0; i < 8; i++ )
			{
				targets.Add( rig.Spawn( "gate.add", new Vector3( 40 + i * 30, 80, 600 ) ) );
				check.True( rig.Wire( source, "Out", targets[i], "A" ) is null, "one source wires into each" );
			}

			rig.Run( 2, 0 );
			policy.MaxWorkMsPerTick = 0.000001f;
			policy.MaxWorkMsBetweenSteps = 0.000001f;
			rig.Feed( source, "A", 7.0 );
			check.True( targets.Any( x => CircuitTestRig.Number( x ) != 7 ), "the budget is spent before all have it" );
			Wait( rig, () => targets.All( x => CircuitTestRig.Number( x ) == 7 ), 200 );
			check.Equal( 8, targets.Count( x => CircuitTestRig.Number( x ) == 7 ), "and every signal still arrives" );
		}
		finally
		{
			policy.MaxWorkMsPerTick = perTick;
			policy.MaxWorkMsBetweenSteps = between;
			rig.Dispose();
		}
	}

	static CircuitHostResult Link( CircuitComponent source, CircuitComponent target, string input, int group, int paint )
		=> CircuitWiring.Link( new CircuitLinkRequest
		{
			Caller = Connection.Local, Source = source, Output = "Out", Target = target,
			Input = input, Group = group, WirePaint = paint
		} );

	static void CheckPaints( CircuitCheck check, CircuitComponent source, CircuitComponent target, string first, string second )
	{
		var prefix = source.GameObject.Id.ToString( "N" ) + ":";
		var entries = (target.WirePaints ?? "").Split( ' ', StringSplitOptions.RemoveEmptyEntries );
		check.Equal( 2, entries.Length, "paint sync has one row per wire from the same source" );
		check.True( entries.Contains( prefix + first ) && entries.Contains( prefix + second ),
			$"paint rows include {first} and {second}" );
	}

	static void Undo( GameObject token )
	{
		CircuitSystem.State().UndoTokens.Undone( new UndoEvent { Objects = new List<GameObject> { token } } );
		if ( token.IsValid() ) token.DestroyImmediate();
	}
}
