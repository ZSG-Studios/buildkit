/// <summary>Route edits preserve live wire identity, palette, and signal delivery.</summary>
public static class CircuitRouteEditTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		try
		{
			var source = rig.Spawn( "gate.add", new Vector3( 0, 0, 600 ) );
			var target = rig.Spawn( "gate.add", new Vector3( 40, 0, 600 ) );
			var anchor = rig.Object( "circuit_test_route_edit_anchor", new Vector3( 20, 12, 600 ) );
			var link = CircuitWiring.Link( new CircuitLinkRequest
			{
				Caller = Connection.Local, Source = source, Output = "Out", Target = target,
				Input = "A", Group = 12109, WirePaint = 6
			} );
			var wire = target.WireInto( "A" );
			check.True( link.Ok && link.Object.IsValid() && wire is not null, "painted link installs with an undo token" );
			if ( !link.Ok || !link.Object.IsValid() || wire is null ) return check.Result();
			rig.Keep( link.Object );
			var ends = target.WireEnds;
			var snapshot = CircuitCableView.Snapshot( target );
			var paint = target.WirePaints;
			var fixedPoint = new Vector3( 30, 8, 600 );
			var route = new CircuitRoute { Paint = 3, Width = 0.35f, Visible = true };
			route.Points.Add( new CircuitBend { Anchor = anchor, Offset = Vector3.Up * 2f } );
			route.Points.Add( new CircuitBend { Fixed = true, Offset = fixedPoint } );

			check.True( CircuitCableView.SetRoute( target, "A", snapshot, route ), "valid route edit succeeds" );
			var saved = wire.Route;
			check.True( saved is not null && saved != route && saved.Points.Count == 2,
				"host copies the payload and retains both bends" );
			if ( saved is null || saved.Points.Count != 2 ) return check.Result();
			check.True( target.WireInto( "A" ) == wire && target.WireEnds == ends, "route edit preserves the original wire and ends" );
			check.Equal( 6, saved.Paint, "route edit preserves existing paint rather than payload paint" );
			check.Equal( paint, target.WirePaints, "route edit preserves published paint" );
			check.Near( 0.35f, saved.Width, 0.0001f, "route edit sets width" );
			check.True( saved.Visible, "route edit opts into gameplay visibility" );
			route.Points[0].Offset = Vector3.Zero;
			check.Near( Vector3.Up * 2f, saved.Points[0].Offset, 0.001f, "caller cannot mutate the stored bend" );

			snapshot = CircuitCableView.Snapshot( target );
			CheckRefusals( check, target, wire, snapshot, saved );
			var view = target.GameObject.GetComponent<CircuitCableView>( true );
			check.True( view.IsValid() && view.Paths.Count == 1 && view.Paths[0] == wire, "local view tracks the live wire" );
			check.True( CircuitCableView.SetVisibility( target, "A", snapshot, false ) && !saved.Visible,
				"hide retains the stored route" );
			check.True( view.IsValid() && view.Paths.Count == 1 && view.Paths[0] == wire,
				"hidden route remains available while Wire is held" );

			var previous = source.WorldPosition;
			anchor.WorldPosition += Vector3.Up * 9f;
			check.Near( anchor.WorldPosition + Vector3.Up * 2f, saved.Points[0].Resolve( previous ), 0.001f,
				"bend follows its moving support" );
			check.Near( fixedPoint, saved.Points[1].Resolve( previous ), 0.001f, "fixed bend keeps its world position" );
			anchor.DestroyImmediate();
			check.Near( previous, saved.Points[0].Resolve( previous ), 0.001f, "deleted support bypasses its bend" );
			rig.Feed( source, "A", 7.0 );
			check.Equal( 7.0, CircuitTestRig.Number( target ), "signal survives anchor removal and visibility changes" );

			snapshot = CircuitCableView.Snapshot( target );
			var straightLink = LinkPainted( source, target, "B", 12110, 6 );
			check.True( straightLink.Ok, "same-colour straight sibling changes the topology" );
			if ( straightLink.Object.IsValid() ) rig.Keep( straightLink.Object );
			check.True( target.WireEnds != ends, "captured wire ends are stale" );
			check.True( !CircuitCableView.SetRoute( target, "A", snapshot, new CircuitRoute { Visible = true } ) &&
				!CircuitCableView.SetVisibility( target, "A", snapshot, true ), "stale topology refuses route and visibility writes" );
			check.True( target.WireInto( "A" ) == wire && wire.Route == saved && !saved.Visible,
				"stale writes preserve wire, route, and visibility" );
			CheckStraightSibling( check, source, target, wire, view );

			CircuitSystem.State().UndoTokens.Undone( new UndoEvent { Objects = new List<GameObject> { link.Object } } );
			check.True( target.WireInto( "A" ) is null && target.WireInto( "B" ) is not null,
				"the original token removes the edited wire and leaves the other input" );
			CheckSameEndpoints( check, rig, source );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static CircuitBatch Preview( CircuitComponent source, CircuitComponent target )
	{
		var batch = new CircuitBatch { Source = source };
		batch.Preview( target, true );
		return batch;
	}

	static CircuitHostResult LinkPainted( CircuitComponent source, CircuitComponent target, string input, int group, int paint )
		=> CircuitWiring.Link( new CircuitLinkRequest
		{
			Caller = Connection.Local, Source = source, Output = "Out", Target = target,
			Input = input, Group = group, WirePaint = paint
		} );

	static void CheckSameEndpoints( CircuitCheck check, CircuitTestRig rig, CircuitComponent source )
	{
		var target = rig.Spawn( "gate.add", source.WorldPosition + new Vector3( 64, 0, 0 ) );
		var first = LinkPainted( source, target, "A", 12111, 1 );
		if ( first.Object.IsValid() ) rig.Keep( first.Object );
		var original = target.WireInto( "A" );
		check.True( first.Ok && original is not null, "the initial same-endpoint wire exists" );
		if ( original is null ) return;
		var ends = target.WireEnds;
		var preview = Preview( source, target );
		var snapshot = CircuitCableView.Snapshot( target );
		check.True( preview.Current() && !string.IsNullOrEmpty( snapshot ), "initial route snapshot is current" );
		var result = LinkPainted( source, target, "A", 12112, 8 );
		if ( result.Object.IsValid() ) rig.Keep( result.Object );
		var replacement = target.WireInto( "A" );
		check.True( result.Ok && replacement is not null && replacement != original, "the same endpoints now belong to a different wire" );
		if ( !result.Ok || replacement is null ) return;
		check.Equal( ends, target.WireEnds, "same endpoint text cannot identify the replacement" );
		check.True( !preview.Current(), "wire replacement invalidates the earlier snapshot" );
		var fresh = CircuitCableView.Snapshot( target );
		check.True( fresh != snapshot, "the route snapshot changes with the wire revision" );
		var saved = replacement.Route;
		var route = new CircuitRoute { Visible = true, Width = 0.4f };
		check.True( !CircuitCableView.SetRoute( target, "A", snapshot, route ), "old route edit is refused" );
		check.True( !CircuitCableView.SetVisibility( target, "A", snapshot, true ), "old visibility edit is refused" );
		check.True( replacement.Route == saved && saved is not null && !saved.Visible, "refusals preserve replacement state" );
		check.True( CircuitCableView.SetRoute( target, "A", fresh, route ), "a fresh route snapshot succeeds" );
		check.True( target.WireInto( "A" ) == replacement && replacement.Route?.Paint == 8 && replacement.Route.Visible,
			"fresh edit preserves the replacement identity and paint" );
	}

	static void CheckStraightSibling( CircuitCheck check, CircuitComponent source, CircuitComponent target, CircuitWire routed, CircuitCableView view )
	{
		var straight = target.WireInto( "B" );
		check.True( straight is not null && straight.Source == source && straight.Route?.Paint == 6 && !straight.Route.Custom,
			"the second wire is straight and shares source and paint with the routed wire" );
		check.True( view.IsValid() && view.Paths.Count == 1 && view.Paths[0] == routed, "only the routed sibling claims a cable entry" );
		var ink = new CircuitWireInk();
		ink.Read( target.WirePaints, true );
		var matches = ink.Sources.Count( row => row.Source == source.GameObject.Id && row.Paint == 6 );
		check.Equal( 2, matches, "the held drawer receives two same-colour rows" );
		check.True( CircuitWireDrawer.Straight( ink, view, source.GameObject.Id, 6 ),
			"the held drawer subtracts one routed occurrence and preserves the straight line" );
		ink.Read( source.GameObject.Id.ToString( "N" ) + ":6", true );
		check.True( !CircuitWireDrawer.Straight( ink, view, source.GameObject.Id, 6 ),
			"a routed wire alone does not also produce a straight line" );
	}

	static void CheckRefusals( CircuitCheck check, CircuitComponent target, CircuitWire wire, string ends, CircuitRoute saved )
	{
		foreach ( var width in new[] { 0.049f, 0.801f, float.NaN } )
			check.True( !CircuitCableView.SetRoute( target, "A", ends, new CircuitRoute { Width = width } ),
				"out-of-range or nonfinite width is refused" );

		var tooMany = new CircuitRoute();
		for ( var index = 0; index < 17; index++ )
			tooMany.Points.Add( new CircuitBend { Fixed = true, Offset = Vector3.Up * index } );
		check.True( !CircuitCableView.SetRoute( target, "A", ends, tooMany ), "17 bends are refused" );
		var bad = new CircuitRoute();
		bad.Points.Add( new CircuitBend { Fixed = true, Offset = new Vector3( float.NaN, 0, 0 ) } );
		check.True( !CircuitCableView.SetRoute( target, "A", ends, bad ), "nonfinite bend offset is refused" );
		bad.Points[0] = new CircuitBend { Offset = Vector3.Zero };
		check.True( !CircuitCableView.SetRoute( target, "A", ends, bad ), "nonfixed bend requires a live support" );
		check.True( target.WireInto( "A" ) == wire && wire.Route == saved && saved.Visible,
			"rejected edits leave the route and visibility intact" );
	}
}
