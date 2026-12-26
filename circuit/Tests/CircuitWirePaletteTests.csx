using Sandbox.UI;

/// <summary>Wire palette colours, selection and existing-route edit behavior on the real sheet.</summary>
public static class CircuitWirePaletteTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var body = new Panel();
		try
		{
			var holder = rig.Object( "wire_palette_tool" );
			holder.Enabled = false;
			var tool = holder.AddComponent<CircuitWireTool>( false );
			tool.WirePaint = 2;
			tool.VisibleCable = false;
			tool.CableWidth = 0.2f;
			tool.SnapRoute = true;
			tool.PortNames = false;

			var pane = new CircuitWireToolSheet( tool );
			body.AddChild( pane );
			CheckPalette( check, body, pane, tool, 2, "initial selection" );
			Select( check, body, pane, tool, 3 );
			Select( check, body, pane, tool, 8 );
			check.True( !tool.VisibleCable && tool.CableWidth == 0.2f && tool.SnapRoute && !tool.PortNames,
				"palette selection leaves other Wire settings alone" );

			var source = rig.Spawn( "input.constant" );
			var target = rig.Spawn( "gate.add" );
			var result = CircuitWiring.Link( new CircuitLinkRequest
			{
				Caller = Connection.Local, Source = source, Output = "Out", Target = target,
				Input = "A", WirePaint = 6
			} );
			if ( result.Object.IsValid() ) rig.Keep( result.Object );
			var wire = target.WireInto( "A" );
			check.True( result.Ok && wire is not null && wire.Route is not null && wire.Route.Paint == 6, "fixture has a real paint-six wire" );
			tool.Aim( new ToolMode.SelectionPoint { GameObject = target.GameObject, LocalTransform = new Transform() } );
			check.True( tool.EditRoute( target, "A", CircuitCableView.Snapshot( target ) ), "enter route edit" );
			pane.Tick();
			CheckPalette( check, body, pane, tool, 6, "existing wire selection" );
			check.Equal( 6, tool.PreviewPaint, "route edit previews the saved paint" );
			check.Equal( 8, tool.WirePaint, "route edit preserves the next wire preference" );
			var snapshot = CircuitCableView.Snapshot( target );
			tool.DraftPaint = 4;
			pane.Tick();
			CheckPalette( check, body, pane, tool, 4, "edited draft selection" );
			check.Equal( 4, tool.PreviewPaint, "live preview uses the draft colour" );
			check.Equal( 8, tool.WirePaint, "draft leaves new wire preference intact" );
			check.True( wire is not null && target.WireInto( "A" ) == wire && wire.Route?.Paint == 6 &&
				CircuitCableView.Snapshot( target ) == snapshot, "the original stays connected and unchanged until Save" );
			tool.CancelWire();
			pane.Tick();
			CheckPalette( check, body, pane, tool, 8, "cancel restores palette selection" );
			check.True( wire is not null && target.WireInto( "A" ) == wire && wire.Route is not null && wire.Route.Paint == 6,
				"palette and cancelled edit preserve the existing wire" );
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
		}
		return check.Result();
	}

	static List<Panel> Choices( Panel pane ) =>
		pane.Descendants.Where( panel => panel.HasClass( "wire-swatch" ) ).ToList();

	static void CheckPalette( CircuitCheck check, Panel body, Panel pane, CircuitWireTool tool, int paint, string phase )
	{
		var cells = Choices( pane );
		check.Equal( 10, cells.Count, phase + " has ten options" );
		if ( cells.Count != 10 ) return;
		for ( var index = 0; index < cells.Count; index++ )
		{
			var cell = cells[index];
			var selected = index == paint;
			var pigments = cell.Descendants.Where( panel => panel.HasClass( "wire-pigment" ) ).ToList();
			var pigment = pigments.FirstOrDefault();
			// The Automatic swatch shows what the wire will get: its value's colour once an output is known
			// (here the edited wire's number), else the accent.
			var expectedInk = index == 0 && tool.Editing ? CircuitPortPick.SignalColour( CircuitType.Number ) : CircuitRoute.Colour( index );
			var markers = cell.Descendants.OfType<IconPanel>().Where( icon => icon.HasClass( "wire-check" ) ).ToList();
			var marker = markers.FirstOrDefault();
			check.Equal( 1, pigments.Count, $"{phase} pigment count for {index}" );
			check.True( pigment is not null && expectedInk.Equals( pigment.Style.BackgroundColor ),
				$"{phase} pigment colour for {index}" );
			check.True( (cell.Style.FlexGrow ?? -1f) == 1f && pigment is not null && (pigment.Style.FlexGrow ?? -1f) == 1f,
				$"{phase} intrinsic swatch and pigment growth for {index}" );
			check.True( (cell.Style.PointerEvents ?? PointerEvents.None) == PointerEvents.All && pigment is not null &&
				(pigment.Style.PointerEvents ?? PointerEvents.All) == PointerEvents.None,
				$"{phase} only the swatch receives pointer input for {index}" );
			check.True( cell.HasClass( "wire-selected" ) == selected, $"{phase} selected class for {index}" );
			check.Equal( 1, markers.Count, $"{phase} native check count for {index}" );
			check.True( marker is not null && marker.Text == "check" && (marker.Style.Opacity ?? -1f) == (selected ? 1f : 0f) &&
				(marker.Style.PointerEvents ?? PointerEvents.All) == PointerEvents.None,
				$"{phase} native check visibility and pointer isolation for {index}" );
		}

		var expected = body.AddChild<Label>();
		var key = $"#circuit.wire.paint{paint}";
		expected.Text = key;
		// Read the engine translation independently. Missing keys must show the authored circuit.lang text.
		var title = expected.Text;
		if ( string.IsNullOrWhiteSpace( title ) || title == key || title == key.Substring( 1 ) )
		{
			var english = new[] { "Accent", "Red", "Orange", "Yellow", "Green", "Blue", "Purple", "Pink", "White", "Black" };
			title = english[paint];
		}
		var header = pane.Descendants.OfType<Label>().FirstOrDefault( label => label.HasClass( "wire-value" ) );
		check.Equal( title, header?.Text, phase + " shows the selected paint name" );
		check.Equal( paint, tool.DraftPaint, phase + " updates the displayed paint" );
		if ( !tool.Editing ) check.Equal( paint, tool.WirePaint, phase + " updates the tool paint" );
		expected.Delete( true );
	}

	static void Select( CircuitCheck check, Panel body, CircuitWireToolSheet pane, CircuitWireTool tool, int paint )
	{
		var cells = Choices( pane );
		if ( cells.Count != 10 ) return;
		// This synchronous fixture checks refresh. Mounted tests exercise the queued click event.
		tool.WirePaint = paint;
		pane.Tick();
		CheckPalette( check, body, pane, tool, paint, $"selection {paint}" );
	}
}
