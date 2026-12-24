/// <summary>
/// The tool's defaults change nothing, its settings round trip, reset clears them, and copy reads
/// a prop's look.
/// </summary>
public static class SurfaceToolTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var go = new GameObject( false, "surface_test_tool" );
		var prop = SurfaceFixture.Prop();
		try
		{
			SurfaceFixture.Reset();
			var tool = go.AddComponent<SurfaceTool>();
			check.True( tool.Settings().IsNeutral(), "defaults change nothing" );
			check.Equal( -1, tool.Slot, "all slots" );
			check.True( tool.Preview, "preview on" );
			check.Equal( "#surface.tool.description", tool.Description, "description phrase" );

			var settings = new SurfaceSettings { Tint = new Color( 0, 0, 1 ), Gloss = 2f, Scale = new Vector2( 2, 2 ) };
			tool.Load( settings );
			check.Equal( settings.Write(), tool.Settings().Write(), "load and read back" );
			tool.SurfacePath = "surfaces/metal.surface";
			tool.ResetSettings();
			check.True( tool.Settings().IsNeutral() && tool.SurfacePath == "", "reset" );

			SurfaceServerHost.Apply( SurfaceFixture.Request( prop, settings ) );
			check.True( tool.Copy( prop ), "copied" );
			check.Equal( settings.Write(), tool.Settings().Write(), "the prop's settings" );
			check.True( !tool.Copy( null ), "nothing to copy" );
			prop.GetComponent<ModelRenderer>().Tint = new Color( 0, 1, 0 );
			SurfaceServerHost.Reset( SurfaceFixture.Request( prop, null ) );
			check.True( tool.Pick( prop, null, -1 ), "picked a plain prop" );
			check.Equal( new Color( 0, 1, 0 ), tool.Settings().Tint, "the Colour tool's tint comes along" );
			check.Equal( "", SurfaceServerHost.Look( prop ), "picking changes nothing on the source" );

			prop.Tags.Add( "world" );
			check.True( tool.Copy( prop ), "a map model's material is copied" );
			check.True( tool.Settings().Material != "" && tool.Settings().Tint == new Color( 0, 1, 0 ), "its material and colour" );
			check.True( tool.Settings().Gloss == 1f && tool.SurfacePath == "", "and nothing else" );
		}
		finally
		{
			SurfaceServerHost.Policy().Reset();
			go.DestroyImmediate();
			SurfaceFixture.Destroy( prop );
		}
		return check.Result();
	}
}
