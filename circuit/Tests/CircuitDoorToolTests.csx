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
			check.Equal( "handle", tool.Hardware, "initial hardware" );
			foreach ( var id in new string[] { "bare", "handle", "key", "keypad", "smart" } )
			{
				tool.Hardware = id;
				check.Equal( id, tool.Hardware, "hardware preset" );
				check.True( CircuitDoorInstall.Valid( id, -512f, 512f, -1 ), "host accepts both limits" );
			}
			tool.Hardware = "unknown";
			check.Equal( "handle", tool.Hardware, "unknown preset falls back" );
			check.True( !CircuitDoorInstall.Valid( "unknown", 0f, 0f, 1 ), "unknown request rejected" );
			tool.Height = 513f;
			tool.Offset = -513f;
			check.Equal( 512f, tool.Height, "height limit" );
			check.Equal( -512f, tool.Offset, "offset limit" );
			tool.Height = float.NaN;
			tool.Offset = float.PositiveInfinity;
			check.Equal( 0f, tool.Height, "nonfinite height" );
			check.Equal( 0f, tool.Offset, "nonfinite offset" );
			tool.BuildSettingsSheet( body );
			var sheet = body.Descendants.OfType<CircuitDoorSheet>().FirstOrDefault();
			if ( sheet is null ) return "missing door sheet";
			var rows = sheet.Descendants.OfType<Panel>().Where( p => p.HasClass( "door-model" ) ).ToList();
			check.Equal( 5, rows.Count, "five models" );
			check.Equal( 5, sheet.Descendants.OfType<Panel>().Count( p => p.HasClass( "door-thumb" ) ), "one thumbnail per model" );
			check.Equal( 4, rows.Count( row => row.Descendants.OfType<Image>().Count( p => p.HasClass( "door-asset" ) ) == 1 ), "one authored thumbnail per hardware option" );
			check.Equal( 1, sheet.Descendants.OfType<IconPanel>().Count( p => p.HasClass( "door-symbol" ) ), "bare option symbol" );
			check.Equal( 1, rows.Count( p => p.HasClass( "selected" ) ), "one selected model" );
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
			var sliders = sheet.Descendants.OfType<SliderControl>().Where( p => p.HasClass( "door-slider" ) ).ToList();
			if ( sliders.Count != 2 ) return "missing door sliders";
			foreach ( var slider in sliders )
			{
				check.Equal( -512f, slider.Min, "slider minimum" );
				check.Equal( 512f, slider.Max, "slider maximum" );
				check.Equal( 0.125f, slider.Step, "fine control" );
			}
			sliders[0].Value = 2.125f;
			sliders[1].Value = -3.5f;
			sheet.Tick();
			check.Equal( 2.125f, tool.Height, "vertical change" );
			check.Equal( -3.5f, tool.Offset, "horizontal change" );
			tool.Height = 23.03125f;
			tool.Hardware = "keypad";
			tool.Flip();
			sheet.Tick();
			sheet.Tick();
			check.Equal( 23.03125f, tool.Height, "precise preset survives slider refresh" );
			check.Equal( -1, tool.Side, "opposite face" );
			tool.ResetPose();
			sheet.Tick();
			check.Equal( 1, tool.Side, "reset face" );
			check.Equal( 0f, tool.Height, "reset height" );
			check.Equal( 0f, tool.Offset, "reset offset" );
			check.Equal( "keypad", tool.Hardware, "reset keeps selection" );
			return check.Result();
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
		}
	}
}
