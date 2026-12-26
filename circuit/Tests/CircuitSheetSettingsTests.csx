using Sandbox.UI;

/// <summary>Setting inputs in the sheets: their own heading in Wire, and the live value in place of the setting once wired.</summary>
public static class CircuitSheetSettingsTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var check = new CircuitCheck();
		var root = new Panel();
		try
		{
			var forcer = rig.Spawn( "physics.forcer" );
			var number = rig.Spawn( "input.constant" );
			var holder = rig.Object( "sheet_settings_tool" );
			holder.Enabled = false;
			var tool = holder.AddComponent<CircuitWireTool>( false );
			tool.FollowAim = true;
			tool.Aim( new ToolMode.SelectionPoint { GameObject = forcer.GameObject, LocalTransform = new Transform() } );
			var wire = new CircuitWireToolSheet( tool );
			root.AddChild( wire );
			check.Equal( 1, Count( wire, "wire-settings-heading" ), "setting inputs share one heading" );

			var live = root.AddChild( new CircuitCatalogSheet( CircuitCatalogSheet.LiveDraft( forcer ), true, true, forcer ) );
			check.Equal( 0, Count( live, "part-wired" ), "an unwired setting keeps its control" );
			tool.PressPort( number, number.Ports.FindOutput( "Out" ) );
			tool.RefreshFit( forcer, Time.NowDouble );
			wire.Tick();
			check.True( Count( wire, "wire-refused" ) > 0 && Count( wire, "wire-note" ) >= Count( wire, "wire-refused" ),
				"a refused input says what would fit" );
			tool.CancelWire();
			tool.PressPort( forcer, forcer.Ports.FindInput( "Strength" ) );
			tool.Aim( new ToolMode.SelectionPoint { GameObject = number.GameObject, LocalTransform = new Transform() } );
			tool.RefreshFit( number, Time.NowDouble );
			wire.Tick();
			check.True( Count( wire, "wire-becomes" ) > 0, "with an input picked first, the outputs say what they would give" );
			tool.CancelWire();
			tool.Aim( new ToolMode.SelectionPoint { GameObject = forcer.GameObject, LocalTransform = new Transform() } );
			wire.Tick();
			check.True( Count( wire, "quiet" ) > 0, "an unwired port shows its kind quietly" );
			check.Equal( null, rig.Wire( number, "Out", forcer, "Strength" ), "wire a setting input" );
			// The sheet's rows are built over a few ticks, and their titles name the settings. A panel that
			// is on no screen ticks no children, and the settings sheet builds its rows when it ticks.
			for ( var tick = 0; tick < 4; tick++ )
			{
				live.Tick();
				foreach ( var fields in live.Descendants.OfType<UISheet>().ToList() ) fields.Tick();
			}
			check.Equal( 1, Count( live, "part-wired" ), "a wired setting shows its wire in place of the control" );
			check.Equal( 1, Count( live, "wire-dot" ), "with the wire's colour beside it" );
			// Every basic physics control offers its hold-or-toggle choice before placing.
			foreach ( var id in new[] { "vector_thruster", "forcer", "hoverball", "hydraulic", "servo", "magnet", "weight", "latch", "wheel", "prop_control" } )
			{
				var draft = CircuitPartSettings.For( new CircuitPlacer( false ) { Entry = "physics." + id } );
				check.True( draft is not null && Json.Serialize( draft ).Contains( "\"ToggleOn\"" ), id + " offers Toggle" );
			}
			// Rows are matched to their inputs by title, as scripts can't read a setting's name or phrase key,
			// so no part may show two settings under one title, in the language shown.
			var parts = 0;
			foreach ( var entry in CircuitCatalog.All() )
			{
				var draft = CircuitPartSettings.For( new CircuitPlacer( entry.IsGate ) { Entry = entry.Id } );
				if ( draft is null ) continue;
				var sheet = new UISheet { Target = Game.TypeLibrary.GetSerializedObject( draft ).Where( p => UISheet.PropertiesAndButtons( p ) ).ToList() };
				sheet.Tick();
				var titles = sheet.Descendants.Where( x => x.HasClass( "sheet-row" ) ).SelectMany( x => x.Children.OfType<Label>() )
					.Where( x => x.HasClass( "label" ) ).Select( x => x.Text ).ToList();
				check.Equal( "", string.Join( ", ", titles.Where( x => titles.Count( y => y == x ) > 1 ).Distinct() ),
					entry.Id + " shows each setting title once" );
				if ( titles.Count > 0 ) parts++;
				sheet.Delete( true );
			}
			check.True( parts > 20, "the titles were read from the sheets" );
			return check.Result();
		}
		finally
		{
			root.Delete( true );
			rig.Dispose();
		}
	}

	static int Count( Panel panel, string name ) => panel.Descendants.Count( x => x.HasClass( name ) );
}
