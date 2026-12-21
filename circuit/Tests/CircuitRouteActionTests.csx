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
			rig.Run( 1, 0 );
			check.Equal( 3.0, CircuitTestRig.Number( target ), "the next host step publishes the remaining input" );
			check.Equal( null, CircuitWiring.Unlink( Connection.Local, target, "B" ), "remaining wire unlinks" );
			check.Equal( "", target.WireSources ?? "", "unlink clears the last source" );
			check.Equal( "", target.WirePaints ?? "", "unlink leaves no paint record" );
		}
		finally { rig.Dispose(); }
		return check.Result();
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
