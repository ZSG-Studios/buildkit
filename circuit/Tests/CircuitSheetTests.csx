using Sandbox.UI;

/// <summary>The Circuit tab and the spawn menu's Tools tab both build these tool sheets, including live readings and the Chip editor.</summary>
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

			var door = holder.AddComponent<CircuitDoorTool>( false );
			foreach ( var mode in new ToolMode[] { spawn, gate, chip, wire, door } )
				check.True( ToolsTab.HasSettings( mode ), "Sandbox Tools builds the sheet for " + mode.Name );

			Catalog( check, spawn, spawn.Place, "sensors", false );
			Catalog( check, gate, gate.Place, "timer", true );
			Editor( check, chip );
			Wire( check, rig, wire );
			wire.Aim( default );
			LiveReadings( check, rig, wire );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	/// <summary>
	/// Builds the Component or Gate tool's panel the way Circuit does, and checks the catalogue
	/// sheet: the tool's whole offer, narrowed by the search box, restored when it is cleared. The
	/// sheet reads the shared placer each tool owns, so the offer is the tool's own either way.
	/// </summary>
	static void Catalog( CircuitCheck check, ICustomSettingsSheet tool, CircuitPlacer place, string search, bool gatesOnly )
	{
		var body = new Panel();
		try
		{
			tool.BuildSettingsSheet( body );

			var what = gatesOnly ? "gate" : "component";
			var catalog = body.Descendants.OfType<CircuitCatalogSheet>().FirstOrDefault();
			check.True( catalog is not null, $"{what}: the sheet body holds the catalogue sheet" );
			if ( catalog is null ) return;

			var expected = place.Choices.Where( entry => CircuitMenu.Visible( entry.Id ) ).ToList();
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
			tool.BuildSettingsSheet( body );

			check.True( body.Descendants.OfType<CircuitChipEditor>().Any(), "chip: the sheet body holds the editor" );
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
			tool.BuildSettingsSheet( body );

			var pane = body.Descendants.OfType<CircuitWireToolSheet>().FirstOrDefault();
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
	/// The Wire tool's pane: the shown part's ports with their live values; a changed value is
	/// shown after the update. The option property changes and keeps its value.
	/// </summary>
	static void LiveReadings( CircuitCheck check, CircuitTestRig rig, CircuitWireTool tool )
	{
		check.True( tool.FollowAim, "wire: follow the aimed part starts on" );
		tool.FollowAim = false;
		check.True( !tool.FollowAim, "the option changes" );
		tool.FollowAim = true;
		check.True( tool.FollowAim, "and keeps its value" );

		var body = new Panel();
		try
		{
			tool.BuildSettingsSheet( body );

			var pane = body.Descendants.OfType<CircuitWireToolSheet>().FirstOrDefault();
			check.True( pane is not null, "wire: the sheet body holds the pane" );
			if ( pane is null ) return;

			var a = rig.Spawn( "gate.add" );
			tool.FollowAim = false;
			check.True( tool.SheetPart is null, "without following and nothing pinned, the pane shows nothing" );
			tool.FollowAim = true;
			check.True( tool.SheetPart is null, "nor with nothing aimed yet" );

			tool.Aim( new ToolMode.SelectionPoint { GameObject = a.GameObject, LocalTransform = new Transform() } );
			check.True( tool.SheetPart == a, "following the aimed part" );
			pane.Tick();

			var rows = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "circuit-port-row" ) ).ToList();
			check.Equal( a.Ports.Inputs.Count + a.Ports.Outputs.Count, rows.Count, "one row per port" );
			var names = rows.Select( x => x.Descendants.OfType<Label>().FirstOrDefault( y => y.HasClass( "circuit-port-name" ) )?.Text ).ToList();
			check.True( names.Contains( "A" ) && names.Contains( "B" ) && names.Contains( "Out" ), "the rows carry the port names" );

			// A changed value shows after the update (and the readout's form wins when there is one).
			a.Accept( "A", CircuitValue.Of( 5.0 ) );
			a.Readout = "A = 5, B = 0 → Out = 0";
			pane.Tick();

			// Read the current rows after the live update.
			rows = pane.Descendants.OfType<Panel>().Where( x => x.HasClass( "circuit-port-row" ) ).ToList();
			var row = rows.FirstOrDefault( x => x.Descendants.OfType<Label>().Any( y => y.HasClass( "circuit-port-name" ) && y.Text == "A" ) );
			var value = row?.Descendants.OfType<Label>().FirstOrDefault( y => y.HasClass( "wire-reading" ) )?.Text;
			check.Equal( "5", value, "the changed value shows" );
			tool.TogglePin();
			tool.FollowAim = false;
			tool.Aim( default );
			pane.Tick();
			check.True( tool.Pinned == a && tool.SheetPart == a && tool.Shown == a, "Wire keeps the pinned part after looking away" );
			tool.TogglePin();
			pane.Tick();
			check.True( tool.Pinned is null && tool.SheetPart is null, "unpin clears the displayed part" );
			check.True( !pane.Descendants.Any( x => x.HasClass( "circuit-port-row" ) ), "unpin clears stale readings" );
			tool.FollowAim = true;

			check.Equal( "3", CircuitWireToolSheet.ValueOf( "ops 1, 2 µs | In = 3 → Out = 4", "In" ), "the readout parser skips a chip's prefix" );
			check.True( CircuitWireToolSheet.ValueOf( "A = 1", "B" ) is null, "and names only the ports it lists" );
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
	/// Check the sixteen current English titles independently of stale engine captions.
	/// Keep native matching elsewhere, including the four existing missing-phrase checks.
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
				var caption = probe.Text;
				switch ( title )
				{
					case "#circuit.component.numpad": caption = "Numpad"; break;
					case "#circuit.component.pod": caption = "Seat Controller"; break;
					case "#circuit.component.lamp": caption = "Light"; break;
					case "#circuit.component.text_screen": caption = "Screen"; break;
					case "#circuit.component.sound_emitter": caption = "Speaker"; break;
					case "#circuit.component.gps": caption = "Motion Sensor"; break;
					case "#circuit.component.ranger": caption = "Range Sensor"; break;
					case "#circuit.component.target_finder": caption = "Target Finder"; break;
					case "#circuit.component.forcer": caption = "Force Beam"; break;
					case "#circuit.component.vector_thruster": caption = "Vector Thruster"; break;
					case "#circuit.component.hoverball": caption = "Hoverball"; break;
					case "#circuit.component.hydraulic": caption = "Hydraulic Controller"; break;
					case "#circuit.component.weight": caption = "Adjustable Weight"; break;
					case "#circuit.component.latch": caption = "Weld Latch"; break;
					case "#circuit.component.radio": caption = "Radio"; break;
					case "#circuit.component.plug": caption = "Data Connector"; break;
				}
				if ( caption == title || caption == title.TrimStart( '#' ) )
				{
					switch ( title )
					{
						case "#circuit.component.keypad": caption = "Keypad"; break;
						case "#circuit.component.feed_camera": caption = "Camera"; break;
						case "#circuit.component.servo": caption = "Servo"; break;
						case "#circuit.component.magnet": caption = "Magnet"; break;
					}
				}
				check.True( label is not null && label.Text == caption,
					$"{what}: row {i} shows {expected[i].Id}: expected {caption}, got {label?.Text}" );
			}
		}
		finally
		{
			probe.Delete( true );
		}
	}
}
