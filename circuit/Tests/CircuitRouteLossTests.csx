/// <summary>Keep the identity of a selected route bend when a different support disappears.</summary>
public static class CircuitRouteLossTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var holder = rig.Object( "route_loss_tool" );
		holder.Enabled = false;
		var tool = holder.AddComponent<CircuitWireTool>( false );
		try
		{
			var source = (CircuitConstant)rig.Spawn( "input.constant", new Vector3( 0, 0, 600 ) );
			var target = rig.Spawn( "gate.add", new Vector3( 100, 0, 600 ) );
			var result = CircuitWiring.Link( new CircuitLinkRequest
			{
				Caller = Connection.Local, Source = source, Output = "Out", Target = target,
				Input = "A", WirePaint = 6
			} );
			if ( result.Object.IsValid() ) rig.Keep( result.Object );
			var wire = target.WireInto( "A" );
			check.True( result.Ok && wire is not null, "live route fixture" );
			if ( !result.Ok || wire is null ) return check.Result();

			LoseSupport( check, rig, tool, target, wire, 0, false );
			LoseSupport( check, rig, tool, target, wire, 2, true );
			LoseSupport( check, rig, tool, target, wire, 1, false );
			RemoveExplicitly( check, rig, tool, target, wire, 0 );
			RemoveExplicitly( check, rig, tool, target, wire, 1 );
			RemoveExplicitly( check, rig, tool, target, wire, 2 );
			LoseBothSupports( check, rig, tool, source, target, wire );
		}
		finally
		{
			tool.CancelWire();
			rig.Dispose();
		}
		return check.Result();
	}

	static List<GameObject> Open( CircuitCheck check, CircuitTestRig rig, CircuitWireTool tool, CircuitComponent target )
	{
		var supports = new List<GameObject>();
		for ( var i = 0; i < 3; i++ )
			supports.Add( rig.Object( "route_loss_support", new Vector3( 75 - i * 25, 10 + i * 20, 600 ) ) );
		var route = new CircuitRoute { Visible = true, Width = 0.35f };
		// Stored routes run source to target. The edit draft starts at the target.
		for ( var i = supports.Count - 1; i >= 0; i-- )
			route.Points.Add( new CircuitBend { Anchor = supports[i], Offset = Vector3.Zero } );
		var installed = CircuitCableView.SetRoute( target, "A", CircuitCableView.Snapshot( target ), route );
		check.True( installed, "install three saved support points" );
		var editing = installed && tool.EditRoute( target, "A", CircuitCableView.Snapshot( target ) );
		check.True( editing && tool.Editing && tool.Bends == 3, "open the real route in edit order" );
		if ( !editing || tool.Bends != 3 ) return null;
		for ( var i = 0; i < supports.Count; i++ )
			check.Near( supports[i].WorldPosition, tool.RoutePoint( i ), 0.001f, "initial draft order " + i );
		tool.MoveBend( 1 );
		check.Equal( 1, tool.MovingBend, "select the middle bend" );
		return supports;
	}

	static void LoseSupport( CircuitCheck check, CircuitTestRig rig, CircuitWireTool tool, CircuitComponent target,
		CircuitWire wire, int lost, bool snap )
	{
		var supports = Open( check, rig, tool, target );
		if ( supports is null ) { tool.CancelWire(); return; }
		var saved = wire.Route;
		var ends = target.WireEnds;
		var positions = supports.Select( part => part.WorldPosition ).ToArray();
		var label = "lost draft support " + lost;
		supports[lost].DestroyImmediate();
		check.True( !supports[lost].IsValid() || supports[lost].IsDestroyed, label + " actually retired" );
		var drop = new Vector3( 109, 18, 607 );
		tool.SnapRoute = snap;
		var placed = tool.PlaceBend( null, drop );
		check.Equal( -1, tool.MovingBend, label + " consumes or cancels the move" );
		if ( lost == 0 )
		{
			check.True( placed && tool.Bends == 2, label + " moves the survivor without appending" );
			Point( check, tool, 0, drop, label + " formerly middle bend moves" );
			Point( check, tool, 1, positions[2], label + " later bend stays put" );
		}
		else if ( lost == 2 )
		{
			check.True( placed && tool.Bends == 2, label + " moves the survivor without appending" );
			Point( check, tool, 0, positions[0], label + " earlier bend stays put" );
			Point( check, tool, 1, new Vector3( drop.x, positions[0].y, positions[0].z ),
				label + " snaps against the surviving predecessor" );
		}
		else
		{
			check.True( !placed && tool.Bends == 2, label + " cancels the lost move without appending" );
			Point( check, tool, 0, positions[0], label + " earlier surviving bend stays put" );
			Point( check, tool, 1, positions[2], label + " later surviving bend is never moved by the cancelled selection" );
			var fresh = drop + new Vector3( 12, 9, 4 );
			check.True( tool.Editing && tool.Connecting && tool.PlaceBend( null, fresh ) &&
				tool.Bends == 3 && tool.MovingBend == -1, label + " next deliberate placement appends exactly once" );
			Point( check, tool, 0, positions[0], label + " deliberate placement preserves first survivor" );
			Point( check, tool, 1, positions[2], label + " deliberate placement preserves second survivor" );
			Point( check, tool, 2, fresh, label + " deliberate placement appends at the exact new point" );
		}

		tool.CancelWire();
		check.True( !tool.Editing && !tool.Connecting && tool.Bends == 0 && tool.MovingBend == -1,
			label + " clears temporary edit state" );
		check.True( target.WireInto( "A" ) == wire && wire.Route == saved && target.WireEnds == ends &&
			wire.IsLive && saved.Points.Count == 3, label + " leaves the committed wire and route identity intact" );
	}

	static void RemoveExplicitly( CircuitCheck check, CircuitTestRig rig, CircuitWireTool tool, CircuitComponent target,
		CircuitWire wire, int removed )
	{
		var supports = Open( check, rig, tool, target );
		if ( supports is null ) { tool.CancelWire(); return; }
		var saved = wire.Route;
		var action = removed == 2 ? "Undo" : "Remove";
		if ( removed == 2 ) tool.UndoBend();
		else tool.RemoveBend( removed );
		check.True( tool.Bends == 2 && tool.MovingBend == -1, action + " clears the move selection" );
		Point( check, tool, 0, supports[removed == 0 ? 1 : 0].WorldPosition, action + " keeps the first survivor" );
		Point( check, tool, 1, supports[removed == 2 ? 1 : 2].WorldPosition, action + " keeps the last survivor" );
		var next = new Vector3( 130, 80, 630 );
		tool.SnapRoute = false;
		check.True( tool.PlaceBend( null, next ) && tool.Bends == 3, "fresh placement after explicit removal appends" );
		Point( check, tool, 2, next, "new point is last and unsnapped" );
		tool.CancelWire();
		check.True( target.WireInto( "A" ) == wire && wire.Route == saved, "cancel preserves the explicit removal control's saved route" );
	}

	static void LoseBothSupports( CircuitCheck check, CircuitTestRig rig, CircuitWireTool tool, CircuitConstant source,
		CircuitComponent target, CircuitWire wire )
	{
		var supports = Open( check, rig, tool, target );
		if ( supports is null ) { tool.CancelWire(); return; }
		var saved = wire.Route;
		var ends = target.WireEnds;
		source.Value = 19;
		rig.Run( 3, 0.02f );
		check.Equal( 19.0, CircuitTestRig.Number( target ), "live signal before either support is lost" );

		supports[0].DestroyImmediate();
		supports[2].DestroyImmediate();
		check.True( (!supports[0].IsValid() || supports[0].IsDestroyed) &&
			(!supports[2].IsValid() || supports[2].IsDestroyed) && supports[1].IsValid() && !supports[1].IsDestroyed,
			"only the selected support survives" );
		var replacement = rig.Object( "route_loss_replacement", new Vector3( 92, 32, 600 ) );
		replacement.WorldRotation = Rotation.FromYaw( 90 );
		var offset = new Vector3( 3, 7, 5 );
		var drop = replacement.WorldTransform.PointToWorld( offset );
		tool.SnapRoute = false;
		check.True( tool.PlaceBend( replacement, drop ) && tool.Bends == 1 && tool.MovingBend == -1,
			"two losses leave one replacement, without an extra append" );
		Point( check, tool, 0, drop, "replacement starts at the picked world point" );
		replacement.WorldPosition += new Vector3( 11, -8, 4 );
		replacement.WorldRotation = Rotation.FromYaw( 180 );
		Point( check, tool, 0, replacement.WorldTransform.PointToWorld( offset ),
			"moved bend retains its local offset on the replacement prop" );

		source.Value = 31;
		rig.Run( 3, 0.02f );
		check.True( target.WireInto( "A" ) == wire && wire.Route == saved && target.WireEnds == ends && wire.IsLive,
			"draft replacement leaves the live wire and its saved route unchanged" );
		check.Equal( 31.0, CircuitTestRig.Number( target ), "fresh signal passes after both losses" );
		tool.CancelWire();
		check.True( !tool.Connecting && tool.Bends == 0 && tool.MovingBend == -1 && wire.Route == saved,
			"cancel clears the draft without saving the replacement" );
	}

	static void Point( CircuitCheck check, CircuitWireTool tool, int index, Vector3 expected, string label )
	{
		check.True( index < tool.Bends, label + " exists" );
		if ( index < tool.Bends ) check.Near( expected, tool.RoutePoint( index ), 0.001f, label );
	}
}
