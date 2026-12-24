using Sandbox.UI;

/// <summary>Isolated settings and presets. No live door is changed.</summary>
public static class CircuitDoorToolTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var body = new Panel();
		var check = new CircuitCheck();
		try
		{
			var holder = rig.Object( "circuit_test_door_tool" );
			holder.Enabled = false;
			var tool = holder.AddComponent<CircuitDoorTool>( false );
			check.Equal( "key", tool.Hardware, "default lock" );
			var options = new string[] { "handle", "key", "keypad", "smart" };
			foreach ( var id in options )
			{
				tool.Hardware = id;
				check.True( CircuitDoorTool.Offers( id ) && tool.Hardware == id, "select lock " + id );
				var count = id == "keypad" ? 2 : 1;
				check.Equal( count, CircuitDoorMount.Parts( id ), "integrated hardware and optional keypad keys for " + id );
				for ( int district = 0; district < 4; district++ )
				{
					var label = id + " style " + district;
					var asset = CircuitDoorMount.ModelFor( id, district );
					var path = CircuitDistrict.Path( CircuitField.Root + "door_" + id + ".vmdl", district );
					check.True( CircuitDoorMount.Available( id, district ) && asset is not null && !asset.IsError &&
						asset.Name == path && asset == CircuitDoorMount.PartModel( id, 0, district ), "thumbnail matches installed lock and lever " + label );
					if ( id == "keypad" )
					{
						var keys = CircuitDoorMount.PartModel( id, 1, district );
						check.True( keys is not null && !keys.IsError && keys.Name == CircuitField.Root + "key_idle.vmdl",
							"only the idle keys are separate " + label );
					}
					check.True( CircuitDoorMount.PartModel( id, count, district ) is null, "no extra handle " + label );
				}
			}
			foreach ( var invalid in new string[] { "bare", "unknown", "", null } )
			{
				tool.Hardware = "smart";
				tool.Hardware = invalid;
				check.Equal( "key", tool.Hardware, "obsolete or invalid preset uses default lock" );
				check.True( !CircuitDoorTool.Offers( invalid ), "invalid hardware cannot be installed" );
			}
			tool.BuildSettingsSheet( body );
			var sheet = body.Descendants.OfType<CircuitDoorSheet>().FirstOrDefault();
			if ( sheet is null ) return "missing door sheet";
			var hardware = sheet.Descendants.First( p => p.HasClass( "door-hardware" ) );
			var rows = hardware.Descendants.Where( p => p.HasClass( "door-model" ) ).ToList();
			if ( rows.Count != options.Length ) return "expected four door hardware options";
			check.True( hardware.Descendants.Any( p => p.HasClass( "door-hint" ) ), "automatic fitting hint" );
			check.True( !hardware.Descendants.Any( p => p is SliderControl || p is TextEntry ||
				p.HasClass( "door-button" ) ), "no manual placement controls" );
			check.Equal( 0, tool.District, "default industrial style" );
			tool.District = 3;
			for ( int i = 0; i < options.Length; i++ )
			{
				var row = rows[i];
				check.True( row.Descendants.OfType<Image>().Count( p => p.HasClass( "door-asset" ) ) == 1,
					"authored thumbnail for " + options[i] );
				tool.Hardware = options[i];
				sheet.Tick();
				check.Equal( options[i], tool.Hardware, "sheet preserves " + options[i] );
				check.Equal( 3, tool.District, "switching locks preserves the selected style" );
				check.Equal( 1, hardware.Descendants.Count( p => p.HasClass( "circuit-district" ) ), "one standard Model picker" );
				check.Equal( 4, hardware.Descendants.Count( p => p.HasClass( "door-asset" ) ), "all hardware thumbnails follow the style" );
				check.True( row.HasClass( "selected" ) && rows.Count( p => p.HasClass( "selected" ) ) == 1, "one selected lock" );
			}
			var modes = sheet.Descendants.OfType<Panel>().First( p => p.HasClass( "door-line" ) )
				.Descendants.OfType<Panel>().Where( p => p.HasClass( "door-button" ) ).ToList();
			if ( modes.Count != 2 ) return "missing door mode switch";
			check.True( modes[0].HasClass( "selected" ) && !modes[1].HasClass( "selected" ), "hardware mode visible" );
			tool.Fading = true;
			sheet.Tick();
			check.True( !modes[0].HasClass( "selected" ) && modes[1].HasClass( "selected" ), "fading mode visible" );
			tool.Fading = false;
			sheet.Tick();
			check.True( modes[0].HasClass( "selected" ) && !modes[1].HasClass( "selected" ), "hardware selection restored" );
			check.Equal( 3, tool.District, "switching modes preserves the selected style" );
			check.Equal( "smart", tool.Hardware, "switching to Fading Door preserves the chosen lock" );
			return check.Result();
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
		}
	}
}
