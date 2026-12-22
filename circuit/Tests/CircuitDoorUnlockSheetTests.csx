using Sandbox.UI;

/// <summary>Verify the unlock window without installing hardware or touching a live door.</summary>
public static class CircuitDoorUnlockSheetTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var body = new Panel();
		var check = new CircuitCheck();
		try
		{
			var holder = rig.Object( "circuit_door_unlock_sheet" );
			holder.Enabled = false;
			var tool = holder.AddComponent<CircuitDoorTool>( false );
			tool.BuildSettingsSheet( body );
			var sheet = body.Descendants.OfType<CircuitDoorSheet>().FirstOrDefault();
			if ( sheet is null ) return "missing door settings";
			check.Equal( 5, tool.UnlockSeconds, "five second default" );
			check.True( Slider( sheet ) is null, "key lock has no timer" );
			tool.Hardware = "keypad";
			sheet.Tick();
			var slider = Slider( sheet );
			if ( slider is null ) return "missing keypad unlock timer";
			check.Equal( 1f, slider.Min, "minimum duration" );
			check.Equal( 60f, slider.Max, "maximum duration" );
			check.Equal( 1f, slider.Step, "whole second increments" );
			check.Equal( 5f, slider.Value, "default shown" );
			slider.Value = 37;
			sheet.Tick();
			check.Equal( 37, tool.UnlockSeconds, "keypad slider updates tool" );
			tool.Hardware = "smart";
			sheet.Tick();
			check.True( Slider( sheet ) == slider, "smart shares the same timer control" );
			check.Equal( 37, tool.UnlockSeconds, "hardware switch preserves duration" );
			tool.UnlockSeconds = 61;
			sheet.Tick();
			check.Equal( 60f, slider.Value, "upper bound reflected on sheet" );
			tool.UnlockSeconds = 0;
			sheet.Tick();
			check.Equal( 1f, slider.Value, "lower bound reflected on sheet" );
			if ( !CircuitCatalog.IsExcluded( "control.fading_door" ) )
			{
				tool.Fading = true;
				sheet.Tick();
				check.True( Slider( sheet ) is null, "fading door keeps its separate settings" );
				tool.Fading = false;
				sheet.Tick();
				check.True( Slider( sheet )?.Value == 1, "restored smart timer" );
			}
			tool.Hardware = "key";
			sheet.Tick();
			check.True( Slider( sheet ) is null, "returning to key removes timer" );
			return check.Result();
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
		}
	}

	static SliderControl Slider( Panel sheet ) =>
		sheet.Descendants.OfType<SliderControl>().SingleOrDefault( x => x.HasClass( "door-seconds" ) );
}
