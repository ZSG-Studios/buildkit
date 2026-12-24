using Sandbox.UI;

public static class CircuitDiscoveryTests
{
	static int Count( Panel panel, string key ) =>
		panel.Descendants.OfType<Panel>().Count( p => p.HasClass( key ) );

	static void Search( CircuitCheck check, CircuitCatalogSheet sheet, TextEntry search, string term, string family )
	{
		search.Text = term;
		sheet.Tick();
		check.Equal( 1, Count( sheet, "circuit-row" ), term + " shows one family" );
		check.True( CircuitMenu.Visible( family ) && CircuitCatalog.Find( family ).Matches( term ), term + " resolves to " + family );
	}

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var place = new CircuitPlacer( false );
		var sheet = new CircuitCatalogSheet( place );
		var gates = new CircuitCatalogSheet( new CircuitPlacer( true ) );
		try
		{
			var search = sheet.Descendants.OfType<TextEntry>().FirstOrDefault( x => x.HasClass( "circuit-search" ) );
			Search( check, sheet, search, "Numpad output", "input.numpad" );
			search.Text = "CCTV";
			sheet.Tick();
			check.Equal( 2, Count( sheet, "circuit-row" ), "CCTV shows Camera and Screen" );
			foreach ( var family in new[] { "display.camera", "display.text_screen" } )
				check.True( CircuitMenu.Visible( family ) && CircuitCatalog.Find( family ).Matches( "CCTV" ), "CCTV resolves to " + family );
			Search( check, sheet, search, "Seat Controller", "input.pod" );
			Search( check, sheet, search, "Data plug", "comms.plug" );
			Search( check, sheet, search, "Data socket", "comms.plug" );
			Search( check, sheet, search, "CCTV flatscreen", "display.text_screen" );
			Search( check, sheet, search, "Console screen", "display.text_screen" );
			Search( check, sheet, search, "Digital screen", "display.text_screen" );
			if ( CircuitVoice.Available() ) Search( check, sheet, search, "Voice speaker", "display.sound_emitter" );
			else
			{
				search.Text = "Voice speaker";
				sheet.Tick();
				check.Equal( 0, Count( sheet, "circuit-row" ), "no Voice speaker without an adapter" );
			}
			Search( check, sheet, search, "Speaker", "display.sound_emitter" );
			search.Text = "GPS";
			sheet.Tick();
			check.Equal( 1, Count( sheet, "motion-match" ), "GPS highlights Position on Motion Sensor" );
			check.Equal( "#circuit.discover.position", CircuitCatalogSheet.MotionHint( " GPS " ), "exact output hint" );
			check.Equal( "input.button", place.Entry, "search never changes function" );
			search.Text = "Fading Door";
			sheet.Tick();
			check.Equal( 1, Count( sheet, "door-redirect" ), "one Door shortcut" );
			check.Equal( 1, Count( sheet, "circuit-row" ), "no duplicate component" );
			check.Equal( 0, Count( sheet, "motion-match" ), "previous match cleared" );
			gates.Descendants.OfType<TextEntry>().FirstOrDefault( x => x.HasClass( "circuit-search" ) ).Text = "Fading Door";
			gates.Tick();
			check.Equal( 0, Count( gates, "door-redirect" ), "separate Gate catalogue" );
			search.Text = "";
			sheet.Tick();
			var button = (CircuitButton)rig.Spawn( "input.button" );
			var light = (CircuitLamp)rig.Spawn( "display.lamp" );
			rig.Wire( button, "Out", light, "On" );
			button.Push( true );
			CircuitSystem.Step( 0.02f );
			check.True( light.ShowingLit, $"default press: button on {button.IsOn}, out {button.Output( "Out" ).IsOn}, wired {light.WireInto( "On" ) is not null}, lamp input {light.Input( "On" ).IsOn}, lamp showing {light.ShowingLit}, queued {CircuitSystem.State().Queued.Count}, deferred {CircuitSystem.State().Deferred.Count}, gate lane items {CircuitSystem.State().Gates.Items}" );
			button.Push( false );
			CircuitSystem.Step( 0.02f );
			check.True( !light.ShowingLit, "default release" );
			var wire = light.WireInto( "On" );
			var settings = "{\"Toggle\":true,\"OffValue\":-7}";
			place.Settings = settings;
			sheet.ShowConnections( button );
			check.Equal( 1, Count( sheet, "port-link" ), "connected output with Advanced closed" );
			sheet.ToggleAdvanced();
			check.Equal( 1, Count( sheet, "port-link" ), "connected output still visible" );
			sheet.ShowConnections( light );
			sheet.ToggleAdvanced();
			check.Equal( 1, Count( sheet, "port-link" ), "connected input still visible" );
			check.Equal( settings, place.Settings, "disclosure preserves draft" );
			check.True( wire is not null && wire == light.WireInto( "On" ), "same connection" );
			sheet.ShowConnections( null );
			check.Equal( 0, Count( sheet, "port-link" ), "lost aim clears connections" );
			foreach ( var item in CircuitCatalog.All() )
			{
				if ( item.IsGate || !CircuitMenu.Visible( item.Id ) ) continue;
				place.Choose( item.Id );
				sheet.Tick();
				check.Equal( 1, Count( sheet, "part-advanced" ), item.Id + " has one Advanced section" );
			}
			return check.Result();
		}
		finally
		{
			sheet.Delete( true );
			gates.Delete( true );
			rig.Dispose();
		}
	}
}
