using Sandbox.UI;

/// <summary>Exercise the real catalogue controls on an isolated tool without editing player presets.</summary>
public static class CircuitTvSheetTests
{
	public static string Run()
	{
		var rig = new CircuitTestRig();
		var body = new Panel();
		var check = new CircuitCheck();
		try
		{
			var holder = rig.Object( "circuit_tv_sheet_test" );
			holder.Enabled = false;
			var tool = holder.AddComponent<CircuitSpawnTool>( false );
			tool.Choose( "input.button" );
			tool.BuildSettingsSheet( body );
			var catalog = body.Descendants.OfType<CircuitCatalogSheet>().FirstOrDefault();
			if ( catalog is null ) return "missing component catalogue";
			check.Equal( 0, Controls( catalog ), "button has no TV controls" );

			tool.Choose( "display.monitor" );
			catalog.Tick();
			check.Equal( 2, Controls( catalog ), "one TV control pair" );
			var slider = catalog.Descendants.OfType<SliderControl>().FirstOrDefault( x => x.HasClass( "tv-slider" ) );
			var field = catalog.Descendants.OfType<TextEntry>().FirstOrDefault( x => x.HasClass( "tv-size" ) );
			if ( slider is null || field is null ) return "missing TV slider or entry";
			check.Equal( 1f, tool.TvScale, "default multiplier" );
			check.Equal( 0.5f, slider.Min, "minimum TV size" );
			check.Equal( 2f, slider.Max, "maximum TV size" );
			check.Equal( 0.05f, slider.Step, "five percent drag increments" );
			slider.Value = 1.65f;
			catalog.Tick();
			check.Near( 1.65f, tool.TvScale, 0.001f, "slider updates tool" );
			check.Equal( tool.TvScale.ToString(), field.Text, "entry mirrors slider" );
			tool.TvScale = 1.375f;
			catalog.Tick();
			catalog.Tick();
			check.Equal( 1.375f, tool.Place.TvScale, "slider does not round a precise preset" );
			check.Equal( 1.375f.ToString(), field.Text, "entry mirrors preset" );
			tool.Place.TvScale = 4f;
			catalog.Tick();
			check.Equal( 2f, tool.TvScale, "upper bound" );
			tool.TvScale = 0f;
			catalog.Tick();
			check.Equal( 0.5f, tool.Place.TvScale, "lower bound" );

			tool.Choose( "input.button" );
			catalog.Tick();
			check.Equal( 0, Controls( catalog ), "leaving TV removes both controls" );
			tool.Choose( "display.monitor" );
			catalog.Tick();
			check.Equal( 2, Controls( catalog ), "returning creates only one pair" );
			check.Equal( 1f, tool.TvScale, "new choice resets size" );
			var gate = new CircuitCatalogSheet( new CircuitPlacer( true ) );
			body.AddChild( gate );
			check.Equal( 0, Controls( gate ), "gate sheet has no TV controls" );
			return check.Result();
		}
		finally
		{
			body.Delete( true );
			rig.Dispose();
		}
	}

	static int Controls( Panel sheet ) => sheet.Descendants.OfType<Panel>()
		.Count( x => x.HasClass( "tv-slider" ) || x.HasClass( "tv-size" ) );
}
