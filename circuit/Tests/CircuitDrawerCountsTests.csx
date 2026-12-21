/// <summary>Count the indexed decisions used by the held Wire draw loop.</summary>
public static class CircuitDrawerCountsTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var source = rig.Spawn( "gate.add", new Vector3( 0, 0, 650 ) );
			var target = rig.Spawn( "gate.add", new Vector3( 48, 0, 650 ) );
			var a = Link( source, target, "A", 12130 );
			var b = Link( source, target, "B", 12131 );
			if ( a.Object.IsValid() ) rig.Keep( a.Object );
			if ( b.Object.IsValid() ) rig.Keep( b.Object );
			check.True( a.Ok && b.Ok, "both same-source wires are live" );

			var ink = new CircuitWireInk();
			ink.Read( target.WirePaints, true );
			check.Equal( 2, ink.Sources.Count, "sync retains both rows with the same source and paint" );
			check.True( !CircuitWireDrawer.DrawIndex( ink, null, -1 ) &&
				!CircuitWireDrawer.DrawIndex( ink, null, ink.Sources.Count ), "invalid indices submit nothing" );
			check.Equal( 2, Count( ink, null ), "two straight wires submit two rows" );

			var bend = new CircuitRoute { Visible = false };
			bend.Points.Add( new CircuitBend { Fixed = true, Offset = new Vector3( 24, 8, 650 ) } );
			check.True( CircuitCableView.SetRoute( target, "A", CircuitCableView.Snapshot( target ), bend ),
				"first wire becomes a hidden routed cable" );
			var view = target.GameObject.GetComponent<CircuitCableView>( true );
			check.True( view.IsValid() && view.Paths.Count == 1, "one routed occurrence is recorded" );
			check.Equal( 1, Count( ink, view ), "only one duplicate occurrence submits a straight line" );

			var prefix = source.GameObject.Id.ToString( "N" ) + ":";
			var other = rig.Object( "circuit_test_unrelated_ink_source" ).Id.ToString( "N" ) + ":6";
			ink.Read( prefix + "6 " + prefix + "1 " + other + " " + prefix + "6", true );
			check.Equal( 3, Count( ink, view ), "routed occurrence does not consume a different source or paint" );

			check.True( CircuitCableView.SetRoute( target, "B", CircuitCableView.Snapshot( target ), bend ),
				"second wire also becomes a hidden routed cable" );
			ink.Read( target.WirePaints, true );
			check.True( view.IsValid() && view.Paths.Count == 2, "both hidden routes remain available to held Wire" );
			check.Equal( 0, Count( ink, view ), "two routed occurrences submit no duplicate straight line" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static int Count( CircuitWireInk ink, CircuitCableView view )
	{
		var submitted = 0;
		for ( var index = 0; index < ink.Sources.Count; index++ )
			if ( CircuitWireDrawer.DrawIndex( ink, view, index ) ) submitted++;
		return submitted;
	}

	static CircuitHostResult Link( CircuitComponent source, CircuitComponent target, string input, int group )
		=> CircuitWiring.Link( new CircuitLinkRequest
		{
			Caller = Connection.Local, Source = source, Output = "Out", Target = target,
			Input = input, Group = group, WirePaint = 6
		} );
}
