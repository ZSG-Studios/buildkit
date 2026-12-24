/// <summary>
/// The per-prop text: all-slot and single-slot settings, the surface, and that nothing set is "".
/// </summary>
public static class SurfaceDocumentTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var document = new SurfaceDocument();
		check.Equal( "", document.Write(), "empty writes nothing" );

		document.Set( -1, SurfaceFixture.Red() );
		document.Set( 2, new SurfaceSettings { Brightness = 2f } );
		var read = SurfaceDocument.Read( document.Write() );
		check.Equal( new Color( 1, 0, 0 ), read.For( 0 ).Tint, "all slots" );
		check.Near( 2f, read.For( 2 ).Brightness, 0.001f, "single slot" );
		check.Equal( Color.White, read.For( 2 ).Tint, "a single slot replaces the all-slot settings" );

		read.Set( 2, new SurfaceSettings() );
		check.Equal( 1, read.Slots.Count, "neutral over a tinted prop keeps the slot plain" );
		read.Set( -1, new SurfaceSettings() );
		check.Equal( 0, read.Slots.Count, "setting all slots clears single ones" );
		check.Equal( "", read.Write(), "and nothing is left" );

		read.Set( 3, new SurfaceSettings() );
		check.Equal( "", read.Write(), "a neutral slot on a plain prop isn't stored" );
		read.Set( SurfaceDocument.MaxSlot + 1, SurfaceFixture.Red() );
		check.Equal( "", read.Write(), "a slot past the maximum is ignored" );

		read.Surface = "surfaces/metal.surface";
		read.OriginalSurface = "surfaces/wood.surface";
		var again = SurfaceDocument.Read( read.Write() );
		check.Equal( "surfaces/metal.surface", again.Surface, "surface" );
		check.Equal( "surfaces/wood.surface", again.OriginalSurface, "original surface" );
		return check.Result();
	}
}
