/// <summary>One unpainted source row can represent several independent live inputs.</summary>
public static class CircuitDefaultDrawerTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var source = rig.Spawn( "gate.add", new Vector3( 0, 0, 650 ) );
			var target = rig.Spawn( "gate.add", new Vector3( 48, 0, 650 ) );
			var a = Link( rig, source, target, "A", 12140, 0 );
			var b = Link( rig, source, target, "B", 12141, 0 );
			if ( !a.IsValid() || !b.IsValid() ) return "expected two independent default links";
			var first = target.WireInto( "A" );
			var second = target.WireInto( "B" );
			var id = source.GameObject.Id.ToString();
			check.True( first is not null && second is not null && first != second &&
				target.WireSources == id && string.IsNullOrEmpty( target.WirePaints ), "A and B share one plain source row" );
			var ink = new CircuitWireInk();
			check.Equal( 1, Count( ink, target, null, 0 ), "two coincident plain wires share a straight beam" );

			var bend = new CircuitRoute();
			bend.Points.Add( new CircuitBend { Fixed = true, Offset = new Vector3( 24, 8, 650 ) } );
			check.True( CircuitCableView.SetRoute( target, "A", CircuitCableView.Snapshot( target ), bend ), "bend A" );
			var view = target.GameObject.GetComponent<CircuitCableView>( true );
			if ( !view.IsValid() || view.Paths.Count != 1 || view.Paths[0] != first ) return "expected only A routed";
			check.Equal( 1, Count( ink, target, view, 0 ), "hidden bent A leaves straight B" );
			check.True( Visible( target, "A", true ), "show bent A" );
			check.Equal( 1, Count( ink, target, view, 0 ), "visible bent A leaves straight B" );
			check.True( Visible( target, "B", true ) && view.Paths.Count == 2, "opt straight B into detailed drawing" );
			check.Equal( 0, Count( ink, target, view, 0 ), "two visible paths suppress both straight submissions" );
			check.True( Visible( target, "B", false ) && Visible( target, "A", false ) && view.Paths.Count == 1 &&
				target.WireInto( "A" ) == first && target.WireInto( "B" ) == second, "hide both without replacing either wire" );
			check.Equal( 1, Count( ink, target, view, 0 ), "hidden straight B returns while A keeps its bend" );

			// Same source string, palette, view and path count. Only the input list changes.
			var ends = target.WireEnds;
			check.Equal( 1, b.RemoveWires(), "undo just B" );
			check.True( target.WireInto( "A" ) == first && target.WireInto( "B" ) is null &&
				target.WireSources == id && string.IsNullOrEmpty( target.WirePaints ) &&
				target.WireEnds != ends && view.Paths.Count == 1, "only routed A survives" );
			check.Equal( 0, Count( ink, target, view, 0 ), "no stale B after undo" );
			var again = Link( rig, source, target, "B", 12142, 0 );
			if ( !again.IsValid() ) return "could not reconnect default B";
			check.Equal( 1, Count( ink, target, view, 0 ), "same ink recovers reconnected B" );
			check.True( CircuitCableView.SetRoute( target, "B", CircuitCableView.Snapshot( target ), bend ) &&
				view.Paths.Count == 2 && string.IsNullOrEmpty( target.WirePaints ), "both default wires bent" );
			check.Equal( 0, Count( ink, target, view, 0 ), "both bent leave no straight submission" );
			check.Equal( 1, again.RemoveWires(), "undo bent B" );

			var painted = Link( rig, source, target, "B", 12143, 6 );
			if ( !painted.IsValid() ) return "could not connect painted B";
			check.True( !string.IsNullOrEmpty( target.WirePaints ) && view.Paths.Count == 1, "mixed palette with only A routed" );
			check.Equal( 1, Count( ink, target, view, 6 ), "only painted B submits" );
			check.Equal( 1, painted.RemoveWires(), "undo painted B" );
			check.True( string.IsNullOrEmpty( target.WirePaints ) && target.WireInto( "A" ) == first, "return to default ink" );
			check.Equal( 0, Count( ink, target, view, 0 ), "paint cache leaves no phantom B" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static int Count( CircuitWireInk ink, CircuitComponent target, CircuitCableView view, int paint )
	{
		ink.ReadTarget( target, view );
		var submitted = 0;
		for ( int i = 0; i < ink.Sources.Count; i++ )
		{
			if ( !CircuitWireDrawer.DrawIndex( ink, view, i ) ) continue;
			if ( ink.Sources[i].Paint != paint ) return -1;
			submitted++;
		}
		return submitted;
	}

	static bool Visible( CircuitComponent target, string input, bool value ) =>
		CircuitCableView.SetVisibility( target, input, CircuitCableView.Snapshot( target ), value );

	static CircuitWireUndoToken Link( CircuitTestRig rig, CircuitComponent source, CircuitComponent target,
		string input, int group, int paint )
	{
		var result = CircuitWiring.Link( new CircuitLinkRequest
		{
			Caller = Connection.Local, Source = source, Output = "Out", Target = target,
			Input = input, Group = group, WirePaint = paint
		} );
		if ( !result.Ok || !result.Object.IsValid() ) return null;
		rig.Keep( result.Object );
		return result.Object.GetComponent<CircuitWireUndoToken>( true );
	}
}
