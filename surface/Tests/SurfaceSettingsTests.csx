/// <summary>
/// Settings text: neutral values are left out, a round trip keeps every value, junk reads as
/// neutral, and the host's ranges clamp what is too wide.
/// </summary>
public static class SurfaceSettingsTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();

		var neutral = new SurfaceSettings();
		check.True( neutral.IsNeutral() && !neutral.Changes(), "defaults are neutral" );
		check.Equal( "{}", neutral.Write(), "neutral writes nothing" );

		var full = new SurfaceSettings
		{
			Material = "materials/dev/reflectivity_30.vmat", Tint = new Color( 0.5f, 0.25f, 1f ), Brightness = 2f,
			Scale = new Vector2( 2, 3 ), Offset = new Vector2( 0.5f, -0.5f ), Scroll = new Vector2( 1, 0 ), Gloss = 3f,
			UseMetalness = true, Metalness = 0f, NormalStrength = 0.5f, Glow = 2f, GlowColor = new Color( 0, 1, 0 ), Opacity = 0.5f
		};
		var read = SurfaceSettings.Read( full.Write() );
		check.Equal( full.Write(), read.Write(), "round trip" );
		check.True( read.UseMetalness && read.Metalness == 0f, "metalness 0 is still set" );

		check.True( SurfaceSettings.Read( "not json" ).IsNeutral(), "junk is neutral" );
		check.True( SurfaceSettings.Read( "{\"brightness\":\"NaN\",\"scale\":\"1\",\"tint\":5}" ).IsNeutral(), "bad values are neutral" );

		var wild = new SurfaceSettings
		{
			Material = "a\\b", Brightness = 100f, Scale = new Vector2( -500, 500 ), Offset = new Vector2( 9, -9 ),
			Scroll = new Vector2( 99, -99 ), Gloss = -1f, NormalStrength = 4f, Glow = 99f, Opacity = 0f, Tint = new Color( 7, -1, float.NaN )
		}.Clamp( new SurfaceRanges() );
		check.Equal( "", wild.Material, "a bad path is dropped" );
		check.Near( 4f, wild.Brightness, 0.001f, "brightness" );
		check.Near( -32f, wild.Scale.x, 0.001f, "scale" );
		check.Near( 1f, wild.Offset.x, 0.001f, "offset" );
		check.Near( -4f, wild.Scroll.y, 0.001f, "scroll" );
		check.Near( 0f, wild.Gloss, 0.001f, "gloss" );
		check.Near( 1f, wild.NormalStrength, 0.001f, "normal" );
		check.Near( 6f, wild.Glow, 0.001f, "glow" );
		check.Near( 0.1f, wild.Opacity, 0.001f, "opacity" );
		check.Equal( new Color( 1, 0, 1 ), wild.Tint, "tint channels" );

		var glow = new SurfaceSettings { Glow = 2f };
		check.Equal( "#surface.unsupported.blend", SurfaceShader.Ignored( "shaders/blendable.shader", glow ), "a blend material can't glow" );
		check.Equal( null, SurfaceShader.Ignored( "shaders/standard.shader", glow ), "a standard material can" );
		check.Equal( null, SurfaceShader.Ignored( "shaders/blendable.shader", new SurfaceSettings() ), "nothing to say when nothing is set" );
		check.Equal( "#surface.unsupported.generic", SurfaceShader.Ignored( "shaders/generic.shader", new SurfaceSettings { Scale = new Vector2( 2, 2 ) } ), "a generic material can't scale" );

		check.Equal( null, SurfaceShader.Ignored( "shaders/blendable.shader", new SurfaceSettings { Scale = new Vector2( 3, 3 ) } ), "a blend material can scale" );

		check.Equal( "", SurfaceText.Path( new string( 'a', 400 ) ), "a long path is refused" );
		check.Equal( "facepunch.thing", SurfaceText.Path( " facepunch.thing " ), "an ident is trimmed" );
		return check.Result();
	}
}
