/// <summary>Route edits preserve the stored wire and the settings for the next draft.</summary>
public static class CircuitRoutePreviewTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		try
		{
			var source = rig.Spawn( "gate.add", new Vector3( 0, 0, 600 ) );
			var target = rig.Spawn( "gate.add", new Vector3( 40, 0, 600 ) );
			var plainTarget = rig.Spawn( "gate.add", new Vector3( 40, 30, 600 ) );
			var tool = rig.Object( "circuit_test_route_preview_tool" ).AddComponent<CircuitWireTool>( false );
			check.True( CircuitWireRegistry.Find( source.GameObject.Id ) == source.GameObject,
				"the live source is available through the real wire registry" );

			// Link the straight sibling first so the custom route must be found by input.
			var straight = Attach( check, rig, source, target, "B", 12156, 2 );
			var custom = Attach( check, rig, source, target, "A", 12157, 6 );
			var plain = Attach( check, rig, source, plainTarget, "A", 12158, 0 );
			if ( straight is null || custom is null || plain is null ) return check.Result();
			var path = new CircuitRoute { Visible = true, Width = 0.35f };
			var corner = new Vector3( 20, 12, 600 );
			path.Points.Add( new CircuitBend { Fixed = true, Offset = corner } );
			var saved = CircuitCableView.SetRoute( target, "A", CircuitCableView.Snapshot( target ), path );
			check.True( saved && custom.Route?.Custom == true && custom.Route.Paint == 6, "routed sibling retains paint six" );
			check.True( straight.Route?.Paint == 2 && !straight.Route.Custom, "parallel sibling is painted and straight" );
			check.True( plain.Route is null, "plain connection has no route metadata" );
			if ( !saved ) return check.Result();

			tool.WirePaint = 8;
			CheckStyle( check, tool, false, 0.2f, "initial next-wire settings" );
			var customRoute = custom.Route;
			var straightRoute = straight.Route;
			var paint = target.WirePaints;
			CheckEdit( check, tool, target, "A", 6, 1 );
			CheckStyle( check, tool, true, 0.35f, "visible edit loads the saved style" );
			if ( tool.Bends == 1 ) check.Near( corner, tool.RoutePoint( 0 ), 0.001f, "draft reads the saved bend" );
			tool.WirePaint = 4;
			check.Equal( 6, tool.PreviewPaint, "changing the palette leaves the active edit paint alone" );
			check.True( tool.PlaceBend( null, corner + Vector3.Up * 4f ), "add a private draft bend" );
			tool.CableWidth = 0.8f;
			Cancel( check, tool, 4 );
			CheckNewDraft( check, tool, source, false, 0.2f );
			Cancel( check, tool, 4 );
			check.True( target.WireInto( "A" ) == custom && custom.Route == customRoute &&
				customRoute.Points.Count == 1 && customRoute.Paint == 6 && customRoute.Visible && target.WirePaints == paint,
				"cancel leaves the real route, its original bend, visibility and published paint intact" );
			check.Near( 0.35f, customRoute.Width, 0.001f, "cancel leaves the real route's width intact" );

			CheckEdit( check, tool, target, "B", 2, 0 );
			Cancel( check, tool, 4 );
			check.True( target.WireInto( "B" ) == straight && straight.Route == straightRoute && target.WirePaints == paint,
				"editing the straight sibling leaves both published colours intact on cancel" );

			CheckNewDraft( check, tool, source, false, 0.2f );
			tool.VisibleCable = true;
			tool.CableWidth = 0.8f;
			Cancel( check, tool, 4 );
			CheckStyle( check, tool, true, 0.8f, "cancel of an ordinary draft keeps its current preference" );

			CheckEdit( check, tool, plainTarget, "A", 0, 0 );
			CheckStyle( check, tool, false, 0.2f, "plain edit loads hidden and thin" );
			tool.CableWidth = 0.3f;
			Cancel( check, tool, 4 );
			check.True( plainTarget.WireInto( "A" ) == plain && plain.Route is null, "plain wire stays plain on cancel" );

			CheckRejectedRecords( check, tool, source, target, plainTarget, straight );
			CheckNewDraft( check, tool, source, true, 0.8f );
			check.Equal( 4, tool.PreviewPaint, "new draft uses the saved palette choice" );
			tool.WirePaint = 9;
			check.Equal( 9, tool.PreviewPaint, "new draft follows palette changes" );
			Cancel( check, tool, 9 );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void CheckRejectedRecords( CircuitCheck check, CircuitWireTool tool, CircuitComponent source, CircuitComponent target,
		CircuitComponent other, CircuitWire straight )
	{
		var snapshot = CircuitCableView.Snapshot( target );
		var paint = target.WirePaints;
		var route = straight.Route;
		var sourceId = source.GameObject.Id.ToString( "N" );
		try
		{
			target.WirePaints = sourceId + ":x " + sourceId + ":6";
			check.True( !tool.EditRoute( target, "B", snapshot ), "malformed palette digit refuses the straight edit" );

			target.WirePaints = other.GameObject.Id.ToString( "N" ) + ":2 " + sourceId + ":6";
			check.True( !tool.EditRoute( target, "B", snapshot ), "well-formed palette row with a stale source refuses the edit" );
			check.True( !tool.Editing && !tool.Connecting && tool.Bends == 0 && tool.PreviewPaint == 4,
				"refusals leave no edit or pending state" );
			CheckStyle( check, tool, true, 0.8f, "refusals leave next-wire style intact" );
			check.True( target.WireInto( "B" ) == straight && straight.Route == route,
				"refusals leave the actual wire intact" );
		}
		finally
		{
			target.WirePaints = paint;
		}
	}

	static void CheckNewDraft( CircuitCheck check, CircuitWireTool tool, CircuitComponent source, bool visible, float width )
	{
		tool.PressPort( source, source.Ports.FindOutput( "Out" ) );
		check.True( tool.Connecting && !tool.Editing, "a real output selection starts a new draft" );
		CheckStyle( check, tool, visible, width, "new draft after cancel" );
	}

	static void CheckStyle( CircuitCheck check, CircuitWireTool tool, bool visible, float width, string phase )
	{
		check.Equal( visible, tool.VisibleCable, phase + " visibility" );
		check.Near( width, tool.CableWidth, 0.001f, phase + " width" );
	}

	static CircuitWire Attach( CircuitCheck check, CircuitTestRig rig, CircuitComponent source,
		CircuitComponent target, string input, int group, int paint )
	{
		var result = CircuitWiring.Link( new CircuitLinkRequest
		{
			Caller = Connection.Local, Source = source, Output = "Out", Target = target,
			Input = input, Group = group, WirePaint = paint
		} );
		if ( result.Object.IsValid() ) rig.Keep( result.Object );
		var wire = target.WireInto( input );
		check.True( result.Ok && result.Object.IsValid() && wire?.Source == source, "real wire on " + input );
		return result.Ok ? wire : null;
	}

	static void CheckEdit( CircuitCheck check, CircuitWireTool tool, CircuitComponent target, string input, int paint, int bends )
	{
		check.True( tool.EditRoute( target, input, CircuitCableView.Snapshot( target ) ), "edit opens on " + input );
		check.True( tool.Connecting && tool.Editing && tool.PendingPart == target && tool.PendingPort?.Id == input,
			"the draft targets the selected input " + input );
		check.Equal( paint, tool.PreviewPaint, "edit paint on " + input );
		check.Equal( bends, tool.Bends, "initial bends on " + input );
	}

	static void Cancel( CircuitCheck check, CircuitWireTool tool, int palette )
	{
		tool.CancelWire();
		check.True( !tool.Connecting && !tool.Editing && tool.Bends == 0, "cancel clears route draft state" );
		check.Equal( palette, tool.WirePaint, "cancel leaves the next-wire preference intact" );
		check.Equal( palette, tool.PreviewPaint, "cancel clears the edit paint" );
	}
}
