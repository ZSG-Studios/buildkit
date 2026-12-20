using Sandbox.UI;

/// <summary>
/// The settings panels, built the way Sandbox's Tools tab builds them. The tab shows a tool's
/// panel only when <c>ToolsTab.HasSettings( tool )</c> is true (a [Property] row without [Hide],
/// or a [Button] method): every Buildkit tool has one now — the Component and Gate tools pass
/// through their visible entry setting, the Chip tool through its file name, and the Wire tool
/// ("Show port names") and Inspect tool ("Follow the aimed part") through the one real option
/// their panes edit. A sheet on the tool then calls the tool's BuildSettingsSheet, so the body
/// holds the catalogue sheet for Component and Gate (listing exactly the entries the tool
/// offers, narrowed by the search box and restored when cleared), the editor for Chip, the Wire
/// pane (the three wiring steps with the current one marked, and the aimed part's ports with
/// their wires) and the Inspect pane (the shown part's ports with their live values).
/// </summary>
public static class CircuitSheetTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var holder = rig.Object( "circuit_test_sheet_tools" );
			holder.Enabled = false;

			var spawn = holder.AddComponent<CircuitSpawnTool>( false );
			var gate = holder.AddComponent<CircuitGateTool>( false );
			var chip = holder.AddComponent<CircuitChipTool>( false );
			var wire = holder.AddComponent<CircuitWireTool>( false );
			var inspect = holder.AddComponent<CircuitInspectTool>( false );

			// The exact check Sandbox's Tools tab makes before it shows anything for a tool.
			check.True( ToolsTab.HasSettings( spawn ), "Component tool has settings" );
			check.True( ToolsTab.HasSettings( gate ), "Gate tool has settings" );
			check.True( ToolsTab.HasSettings( chip ), "Chip tool has settings (its editor is the panel)" );
			check.True( ToolsTab.HasSettings( wire ), "Wire tool has settings (its pane is the panel)" );
			check.True( ToolsTab.HasSettings( inspect ), "Inspect tool has settings (its pane is the panel)" );

			Catalog( check, spawn, spawn.Place, "sensors", false );
			Catalog( check, gate, gate.Place, "timer", true );
			Editor( check, chip );
			Wire( check, rig, wire );
			Inspect( check, rig, inspect );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	/// <summary>
	/// Builds the Component or Gate tool's panel the way Sandbox does, and checks the catalogue
	/// sheet: the tool's whole offer, narrowed by the search box, restored when it is cleared. The
	/// sheet reads the shared placer each tool owns, so the offer is the tool's own either way.
	/// </summary>
	static void Catalog( CircuitCheck check, ToolMode tool, CircuitPlacer place, string search, bool gatesOnly )
	{
		var body = new Panel();
		try
		{
			var sheet = new UISheet { Target = tool };
			body.AddChild( sheet );
			sheet.Rebuild();

			var what = gatesOnly ? "gate" : "component";
			var catalog = sheet.Descendants.OfType<CircuitCatalogSheet>().FirstOrDefault();
			check.True( catalog is not null, $"{what}: the sheet body holds the catalogue sheet" );
			if ( catalog is null ) return;

			var expected = place.Choices.ToList();
			var rows = Rows( catalog );
			check.Equal( expected.Count, rows.Count, $"{what}: every offered entry is listed" );
			TitlesMatch( check, rows, expected, what );
			check.True( expected.All( x => x.IsGate == gatesOnly ), $"{what}: no cross-category entries" );
			check.Equal( 1, rows.Count( x => x.HasClass( "selected" ) ), $"{what}: one default selection" );

			var box = catalog.Descendants.OfType<TextEntry>().FirstOrDefault();
			check.True( box is not null, $"{what}: the catalogue has a search box" );
			if ( box is null ) return;

			box.Text = search;
			catalog.Tick();
			var matched = expected.Where( x => x.Matches( search ) ).ToList();
			check.True( matched.Count >= 1 && matched.Count < expected.Count, $"{what}: '{search}' matches some entries but not all" );
			check.Equal( matched.Count, Rows( catalog ).Count, $"{what}: the search narrows the list to the matches" );
			TitlesMatch( check, Rows( catalog ), matched, what );

			box.Text = "";
			catalog.Tick();
			check.Equal( expected.Count, Rows( catalog ).Count, $"{what}: clearing the search restores the full list" );
		}
		finally
		{
			body.Delete( true );
		}
	}

	/// <summary>
	/// Builds the Chip tool's panel, whose sheet is the editor.
	/// </summary>
	static void Editor( CircuitCheck check, CircuitChipTool tool )
	{
		var body = new Panel();
		try
		{
			var sheet = new UISheet { Target = tool };
			body.AddChild( sheet );
			sheet.Rebuild();

			check.True( sheet.Descendants.OfType<CircuitChipEditor>().Any(), "chip: the sheet body holds the editor" );
		}
		finally
		{
			body.Delete( true );
		}
	}

	/// <summary>
	/// The Wire tool's pane: the three wiring steps (the current one marked), and with a part
	/// aimed one row per port with its kind and where its wires go. The option property changes
	/// and keeps its value.
	/// </summary>
	static void Wire( CircuitCheck check, CircuitTestRig rig, CircuitWireTool tool )
	{
		check.True( tool.PortNames, "wire: port names start on" );
		tool.PortNames = false;
		check.True( !tool.PortNames, "the option changes" );
		tool.PortNames = true;
		check.True( tool.PortNames, "and keeps its value" );

		var body = new Panel();
		try
		{
			var sheet = new UISheet { Target = tool };
			body.AddChild( sheet );
			sheet.Rebuild();

			var pane = sheet.Descendants.OfType<CircuitWireToolSheet>().FirstOrDefault();
			check.True( pane is not null, "wire: the sheet body holds the pane" );
			if ( pane is null ) return;

			check.Equal( 3, pane.Descendants.OfType<Panel>().Count( x => x.HasClass( "circuit-step" ) ), "the pane lists the three steps of wiring" );
			check.Equal( 0, MarkedStep( pane ), "with the pick step marked first" );

			// Start a wire: the second step is the current one.
			var a = rig.Spawn( "gate.add" );
			tool.PressPort( a, a.Ports.FindOutput( "Out" ) );
			pane.Tick();
			check.Equal( 1, MarkedStep( pane ), "starting a wire marks the other-end step" );
			tool.CancelWire();

			// Aim at a part: one row per port, named, kinds shown, wires named.
			tool.Aim( new ToolMode.SelectionPoint { GameObject = a.GameObject, LocalTransform = new Transform() } );
			check.True( tool.Aimed == a, "the tool is aimed at the part" );
			var b = rig.Spawn( "gate.negate" );
			check.True( rig.Wire( a, "Out", b, "A" ) is null, "a wire to show" );
			pane.Tick();

			var rows = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "circuit-port-row" ) ).ToList();
			check.Equal( a.Ports.Inputs.Count + a.Ports.Outputs.Count, rows.Count, "one row per port of the aimed part" );
			var names = rows.Select( x => x.Descendants.OfType<Label>().FirstOrDefault( y => y.HasClass( "circuit-port-name" ) )?.Text ).ToList();
			check.True( names.Contains( "A" ) && names.Contains( "B" ) && names.Contains( "Out" ), "the rows carry the port names: " + string.Join( ",", names ) );
			check.True( rows.Any( x => x.HasClass( "wire" ) ), "a port with wires is marked as wired" );

			var kinds = rows.SelectMany( x => x.Descendants.OfType<Label>().Where( y => y.HasClass( "circuit-port-kind" ) ) ).ToList();
			check.True( kinds.All( x => x.Text != null && (x.Text.Contains( "Number" ) || x.Text.Contains( "number" ) || x.Text.StartsWith( "#" )) ), "each row shows the port's kind" );
		}
		finally
		{
			body.Delete( true );
		}
	}

	/// <summary>
	/// The Inspect tool's pane: the shown part's ports with their live values; a changed value is
	/// shown after the update. The option property changes and keeps its value.
	/// </summary>
	static void Inspect( CircuitCheck check, CircuitTestRig rig, CircuitInspectTool tool )
	{
		check.True( tool.FollowAim, "inspect: follow the aimed part starts on" );
		tool.FollowAim = false;
		check.True( !tool.FollowAim, "the option changes" );
		tool.FollowAim = true;
		check.True( tool.FollowAim, "and keeps its value" );

		var body = new Panel();
		try
		{
			var sheet = new UISheet { Target = tool };
			body.AddChild( sheet );
			sheet.Rebuild();

			var pane = sheet.Descendants.OfType<CircuitInspectToolSheet>().FirstOrDefault();
			check.True( pane is not null, "inspect: the sheet body holds the pane" );
			if ( pane is null ) return;

			var a = rig.Spawn( "gate.add" );
			tool.FollowAim = false;
			check.True( tool.SheetPart is null, "without following and nothing pinned, the pane shows nothing" );
			tool.FollowAim = true;
			check.True( tool.SheetPart is null, "nor with nothing aimed yet" );

			tool.Aim( new ToolMode.SelectionPoint { GameObject = a.GameObject, LocalTransform = new Transform() } );
			check.True( tool.SheetPart == a, "following the aimed part" );
			pane.Tick();

			var rows = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "circuit-value-row" ) ).ToList();
			check.Equal( a.Ports.Inputs.Count + a.Ports.Outputs.Count, rows.Count, "one row per port" );
			var names = rows.Select( x => x.Descendants.OfType<Label>().FirstOrDefault( y => y.HasClass( "circuit-port-name" ) )?.Text ).ToList();
			check.True( names.Contains( "A" ) && names.Contains( "B" ) && names.Contains( "Out" ), "the rows carry the port names" );

			// A changed value shows after the update (and the readout's form wins when there is one).
			a.Accept( "A", CircuitValue.Of( 5.0 ) );
			a.Readout = "A = 5, B = 0 → Out = 0";
			pane.Tick();

			// The pane rebuilt (the key changed), so read the fresh rows.
			rows = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "circuit-value-row" ) ).ToList();
			var row = rows.FirstOrDefault( x => x.Descendants.OfType<Label>().Any( y => y.HasClass( "circuit-port-name" ) && y.Text == "A" ) );
			var value = row?.Descendants.OfType<Label>().FirstOrDefault( y => y.HasClass( "circuit-port-value" ) )?.Text;
			check.True( value is not null && value.Contains( "5" ), "the changed value shows: " + value );

			check.Equal( "3", CircuitInspectToolSheet.ValueOf( "ops 1, 2 µs | In = 3 → Out = 4", "In" ), "the readout parser skips a chip's prefix" );
			check.True( CircuitInspectToolSheet.ValueOf( "A = 1", "B" ) is null, "and names only the ports it lists" );
		}
		finally
		{
			body.Delete( true );
		}
	}

	// Which of the three step rows carries the accent (0-based; -1 when none does).
	static int MarkedStep( Panel pane )
	{
		var index = 0;
		foreach ( var step in pane.Descendants.OfType<Panel>() )
		{
			if ( !step.HasClass( "circuit-step" ) ) continue;
			if ( step.HasClass( "on" ) ) return index;

			index++;
		}

		return -1;
	}

	// The catalogue's rows, in list order. Scripts can't read the sheet's private list, so the
	// rows are read off the panels the way the browser test reads Blueprint's.
	static List<Panel> Rows( Panel catalog ) => catalog.Descendants.OfType<Panel>().Where( x => x.HasClass( "circuit-row" ) ).ToList();

	/// <summary>
	/// The rows sit in menu order, so each shows its entry's name phrase. What the engine makes of
	/// the phrase depends on when its language data is ready (the harness has shown both the key
	/// and the resolved English), so a probe label is filled with the same phrase right here and
	/// its text is the third accepted form beside the raw key and the key without its '#'.
	/// </summary>
	static void TitlesMatch( CircuitCheck check, List<Panel> rows, List<CircuitCatalogEntry> expected, string what )
	{
		var probe = new Label();
		try
		{
			for ( var i = 0; i < rows.Count && i < expected.Count; i++ )
			{
				var label = rows[i].Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "circuit-title" ) );
				var title = expected[i].Title;
				probe.Text = title;
				check.True( label is not null && (label.Text == title || label.Text == title.TrimStart( '#' ) || label.Text == probe.Text),
					$"{what}: row {i} shows {expected[i].Id}: {label?.Text}" );
			}
		}
		finally
		{
			probe.Delete( true );
		}
	}
}
