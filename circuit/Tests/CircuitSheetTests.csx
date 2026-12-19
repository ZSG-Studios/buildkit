using Sandbox.UI;

/// <summary>
/// The settings panels, built the way Sandbox's Tools tab builds them. The tab shows a tool's
/// panel only when <c>ToolsTab.HasSettings( tool )</c> is true (a [Property] row without [Hide],
/// or a [Button] method): the Component and Gate tools pass through their visible entry setting,
/// the Chip tool through its file name, and Wire and Inspect have neither on purpose, so Sandbox
/// shows its "no settings" note for them. A sheet on the tool then calls the tool's
/// BuildSettingsSheet, so the body holds the catalogue sheet for Component and Gate (listing
/// exactly the entries the tool offers, narrowed by the search box and restored when cleared) and
/// the editor for Chip.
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
			check.True( !ToolsTab.HasSettings( wire ), "Wire tool has no settings by design" );
			check.True( !ToolsTab.HasSettings( inspect ), "Inspect tool has no settings by design" );

			Catalog( check, spawn, "sensors", false );
			Catalog( check, gate, "timer", true );
			Editor( check, chip );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	/// <summary>
	/// Builds the Component or Gate tool's panel the way Sandbox does, and checks the catalogue
	/// sheet: the tool's whole offer, narrowed by the search box, restored when it is cleared.
	/// </summary>
	static void Catalog( CircuitCheck check, CircuitPlaceTool tool, string search, bool gatesOnly )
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

			var expected = tool.Choices.ToList();
			var rows = Rows( catalog );
			check.Equal( expected.Count, rows.Count, $"{what}: every offered entry is listed" );
			TitlesMatch( check, rows, expected, what );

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
