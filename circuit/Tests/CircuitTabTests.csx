using Sandbox.UI;
using System.Text.Json.Nodes;

public static class CircuitTabTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var tab = new CircuitTab();
		var part = new CircuitPlacer( false );
		var panel = new CircuitCatalogSheet( part, true );
		try
		{
			CheckTab( check, tab );
			check.Equal( 0, panel.Descendants.OfType<Panel>().Count( p => p.HasClass( "circuit-list" ) ), "no duplicate catalogue" );
			check.Equal( 1, panel.Descendants.OfType<UISheet>().Count( x => x.HasClass( "part-fields" ) ), "one button settings sheet" );
			check.Equal( 1, panel.Descendants.OfType<UISheet>().Count( x => x.HasClass( "part-tag" ) ), "one tag colour row" );
			var button = CircuitPartSettings.For( part ) as CircuitButtonDraft;
			if ( button is null ) return "missing button fields";
			check.Near( 1f, button.OnValue, 0.001f, "button default" );
			part.Settings = "{\"OffValue\":-2}";
			button.Toggle = true;
			button.OnValue = 3.5f;
			var saved = JsonNode.Parse( part.Settings ).AsObject();
			check.True( Json.FromNode<bool>( saved["Toggle"] ), "boolean edit" );
			check.Near( 3.5f, Json.FromNode<float>( saved["OnValue"] ), 0.001f, "placement value" );
			check.Near( -2f, button.OffValue, 0.001f, "copied field retained" );
			part.Choose( "display.console_screen" );
			button.OnValue = 77;
			check.True( part.Settings is null, "discard old field after switch" );
			var screen = CircuitPartSettings.For( part ) as CircuitConsoleScreenDraft;
			if ( screen is null ) return "missing console settings";
			screen.Lines = 4;
			screen.TextSize = 20;
			check.Equal( 4, screen.Lines, "console setting" );
			check.Near( 20f, screen.TextSize, 0.001f, "inherited screen setting" );
			part.ResetSettings();
			check.Equal( 8, screen.Lines, "reset reflects original defaults" );
			part.Choose( "display.monitor" );
			panel.Tick();
			check.Equal( 1, panel.Descendants.OfType<SliderControl>().Count( p => p.HasClass( "tv-slider" ) ), "one TV size control" );
			var gate = new CircuitPlacer( true );
			gate.Choose( "gate.delay" );
			check.True( CircuitPartSettings.For( gate ) is CircuitDelayGateDraft, "configurable gate" );
			var count = 0;
			foreach ( var entry in CircuitCatalog.All().Where( any => !any.IsExtension ) )
			{
				var edit = new CircuitPlacer( entry.IsGate );
				if ( CircuitVoice.Disabled( entry.Id ) ) edit.Entry = entry.Id;
				else edit.Choose( entry.Id );
				var fields = CircuitPartSettings.For( edit );
				if ( fields is null ) continue;
				count++;
				var rows = Game.TypeLibrary.GetSerializedObject( fields )
					.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
				check.True( rows.Count > 0, "editable fields for " + entry.Id );
			}
			check.True( CircuitCatalog.Find( "input.camera" ) is null, "no player camera tool" );
			check.Equal( 35, count, "all configurable gate and component drafts" );
			part.Choose( "display.lamp" );
			var lamp = CircuitPartSettings.For( part ) as CircuitLampDraft;
			if ( lamp is null ) return "missing lamp settings";
			lamp.Colour = Color.Red;
			check.Equal( Color.Red, lamp.Colour, "colour round trip" );
			part.Choose( "input.constant" );
			var constant = CircuitPartSettings.For( part ) as CircuitConstantDraft;
			if ( constant is null ) return "missing constant settings";
			constant.Message = "A \"quoted\" value";
			check.Equal( "A \"quoted\" value", constant.Message, "text round trip" );
			return check.Result();
		}
		finally
		{
			panel.Delete( true );
			tab.Delete( true );
		}
	}

	static void CheckTab( CircuitCheck check, CircuitTab tab )
	{
		foreach ( var id in new[] { "circuit_spawn", "circuit_wire", "circuit_gate", "circuit_chip", "circuit_door" } )
			check.True( CircuitTab.Available( id ), id + " remains available by its tool ID" );
		check.True( !CircuitTab.Available( "circuit_missing_tool" ), "absent tool is not offered" );

		var devices = CircuitCatalog.All().Where( entry => !entry.IsGate && CircuitMenu.Visible( entry.Id ) ).ToList();
		var gates = CircuitCatalog.Gates().Where( entry => CircuitMenu.Visible( entry.Id ) ).ToList();
		var deviceTitles = devices.Select( entry => CircuitSheetPhrase.Resolve( entry.Title ) ).ToList();
		var gateTitles = gates.Select( entry => CircuitSheetPhrase.Resolve( entry.Title ) ).ToList();
		var added = devices.Count( entry => entry.IsExtension );
		check.Equal( CircuitVoice.Available() ? 25 : 24, deviceTitles.Count - added, "25 built-in device families" );
		check.Equal( CircuitVoice.Available() ? 67 : 66, gateTitles.Count, "all 67 gates are directly discoverable" );
		var actions = new List<string>
		{
			CircuitSheetPhrase.Resolve( "#circuit.tool.wire.name" ),
			CircuitSheetPhrase.Resolve( "#circuit.chip.tool.name" ),
			CircuitSheetPhrase.Resolve( "#circuit.tool.door.name" )
		};
		var expected = actions.Concat( deviceTitles ).Concat( gateTitles ).ToList();
		CheckRows( check, expected, RowTitles( tab ), "initial Circuit list" );
		var topRows = tab.Descendants.OfType<Panel>().Where( row => row.HasClass( "ct-tool" ) ).ToList();
		var topTitles = topRows.Select( row => row.Descendants.OfType<Label>()
			.FirstOrDefault( label => label.HasClass( "ct-name" ) )?.Text ).ToList();
		check.Equal( 3, topRows.Count, "only Wire, Expression chip and Door are top-level actions" );
		check.True( topTitles.SequenceEqual( actions ), "top-level actions keep their order" );
		check.Equal( (CircuitVoice.Available() ? 92 : 90) + added, tab.Descendants.OfType<Panel>().Count( row => row.HasClass( "ct-entry" ) ), "all device families and gate rows" );
		CheckCategories( check, tab, devices.Concat( gates ), "initial Circuit list" );
		check.True( tab.Descendants.OfType<Label>().Any( label => label.Text == CircuitSheetPhrase.Resolve( "#circuit.tab.title" ) ),
			"Circuit heading uses its own tab phrase" );

		var filters = tab.Descendants.OfType<TextEntry>().Where( x => x.HasClass( "ct-filter" ) ).ToList();
		check.Equal( 1, filters.Count, "one Circuit search entry is available" );
		var filter = filters.FirstOrDefault();
		if ( filter is null ) return;
		check.Equal( CircuitSheetPhrase.Resolve( "#circuit.tab.search" ), filter.Placeholder, "Circuit search placeholder" );

		foreach ( var term in new[] { "component", "components" } )
		{
			filter.Text = term;
			tab.Tick();
			CheckRows( check, deviceTitles, RowTitles( tab ), term + " returns every direct device row" );
			CheckCategories( check, tab, devices, term + " headers" );
		}
		foreach ( var term in new[] { "gate", "gates" } )
		{
			filter.Text = term;
			tab.Tick();
			CheckRows( check, gateTitles, RowTitles( tab ), term + " returns the 67 direct gate rows" );
			CheckCategories( check, tab, gates, term + " headers" );
		}

		CheckSearch( check, tab, filter, "wIrE", "#circuit.tool.wire.name" );
		CheckSearch( check, tab, filter, "inspect", "#circuit.tool.wire.name" );
		CheckSearch( check, tab, filter, "pin", "#circuit.tool.wire.name" );
		CheckSearch( check, tab, filter, "XOR", CircuitCatalog.Find( "gate.xor" ).Title );
		if ( !CircuitVoice.Available() )
		{
			foreach ( var id in new[] { "input.microphone", "output.voice_speaker", "gate.voice_command" } )
			{
				var caption = CircuitSheetPhrase.Resolve( CircuitCatalog.Find( id ).Title );
				filter.Text = caption;
				tab.Tick();
				check.True( !RowTitles( tab ).Contains( caption ), "no tool tab row for " + id );
			}
			CheckSearch( check, tab, filter, "sound", "#circuit.component.sound_emitter" );
		}
		else CheckSearch( check, tab, filter, "Voice Speaker", "#circuit.component.sound_emitter" );
		CheckSearch( check, tab, filter, "player filter", CircuitCatalog.Find( "gate.player_filter" )?.Title ?? "#circuit.gate.player_filter" );
		CheckSearch( check, tab, filter, "delay", CircuitCatalog.Find( "gate.delay" ).Title );
		CheckSearch( check, tab, filter, "arithmetic", CircuitCatalog.Find( "gate.add" ).Title );
		CheckSearch( check, tab, filter, "E2", "#circuit.chip.tool.name" );
		CheckSearch( check, tab, filter, "Expression", "#circuit.chip.tool.name" );
		CheckSearch( check, tab, filter, "fading", "#circuit.discover.fade" );
		check.Equal( "display.text_screen", CircuitMenu.Family( "display.monitor" ), "Video belongs to the Screen family" );
		CheckSearch( check, tab, filter, "speedometer", CircuitCatalog.Find( "sensor.gps" ).Title );
		check.True( tab.Descendants.OfType<Label>().Any( label =>
			label.Text == CircuitSheetPhrase.Resolve( "#circuit.discover.movement" ) ),
			"Motion alias still displays its Movement hint" );

		foreach ( var sibling in new[] { "align", "stack", "blueprint" } )
		{
			check.True( !CircuitTab.Available( sibling ), sibling + " is excluded by Circuit's mode allowlist" );
			filter.Text = sibling;
			tab.Tick();
			check.Equal( 0, RowTitles( tab ).Count, sibling + " is not listed or searchable in Circuit" );
			check.True( tab.Descendants.OfType<Label>().Any( label => label.Text == CircuitSheetPhrase.Resolve( "#circuit.tab.empty" ) ),
				sibling + " search displays the Circuit empty state" );
		}
		filter.Text = "";
		tab.Tick();
		CheckRows( check, expected, RowTitles( tab ), "cleared filter restores Circuit rows once" );

		var menu = new Panel();
		try
		{
			menu.AddClass( "open" );
			var wrapper = menu.AddChild<Panel>( "menu-wrapper" );
			var reopened = wrapper.AddChild<CircuitTab>();
			var search = reopened.Descendants.OfType<TextEntry>().FirstOrDefault( x => x.HasClass( "ct-filter" ) );
			CheckRows( check, expected, RowTitles( reopened ), "new Circuit menu instance" );
			check.True( search is not null && string.IsNullOrEmpty( search.Text ), "new Circuit menu search starts clean" );
			if ( search is null ) return;

			for ( var i = 0; i < 2; i++ )
			{
				menu.SetClass( "open", false );
				search.Text = "wire";
				reopened.Tick();
				CheckRows( check, expected, RowTitles( reopened ), "closed Circuit menu leaves rows alone" );

				menu.SetClass( "open", true );
				CheckSearch( check, reopened, search, "wire", "#circuit.tool.wire.name" );
				search.Text = "";
				reopened.Tick();
				CheckRows( check, expected, RowTitles( reopened ), "reopened menu restores rows without duplicates" );
			}
		}
		finally { menu.Delete( true ); }
	}

	static void CheckCategories( CircuitCheck check, CircuitTab tab, IEnumerable<CircuitCatalogEntry> entries, string label )
	{
		var expected = entries.Select( entry => entry.Category ).Distinct().Select( key => CircuitSheetPhrase.Resolve( key ) ).ToList();
		var actual = tab.Descendants.OfType<Label>().Where( header => header.HasClass( "ct-section" ) )
			.Select( header => header.Text ).ToList();
		CheckRows( check, expected, actual, label );
	}

	static List<string> RowTitles( CircuitTab tab ) =>
		tab.Descendants.OfType<Label>().Where( label => label.HasClass( "ct-name" ) ).Select( label => label.Text ).ToList();

	static void CheckRows( CircuitCheck check, List<string> expected, List<string> actual, string label )
	{
		check.Equal( expected.Count, actual.Count, label + " row count (unexpected: " + string.Join( ", ", actual.Except( expected ) )
			+ "; repeated: " + string.Join( ", ", actual.Where( text => actual.Count( other => other == text ) > 1 ).Distinct() ) + ")" );
		foreach ( var title in expected.Distinct() )
			check.Equal( expected.Count( text => text == title ), actual.Count( text => text == title ),
				label + " has the expected number of " + title + " rows" );
	}

	static void CheckSearch( CircuitCheck check, CircuitTab tab, TextEntry filter, string query, string phrase )
	{
		filter.Text = query;
		tab.Tick();
		var title = CircuitSheetPhrase.Resolve( phrase );
		check.Equal( 1, RowTitles( tab ).Count( row => row == title ), query + " returns the expected Circuit row once" );
	}
}
