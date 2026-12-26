/// <summary>A Pixels screen is one sheet and one small texture, rewritten only where the picture changed.</summary>
public static class CircuitPixelSheetTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		if ( !scene.Camera.IsValid() ) return "A playing camera is required";
		check.Equal( 0, (int)CircuitPixelSheet.Stored( 0 ), "black stays black" );
		check.Equal( 255, (int)CircuitPixelSheet.Stored( 255 ), "full light stays full" );
		check.Equal( 188, (int)CircuitPixelSheet.Stored( 128 ), "half light is stored as the texture needs it" );
		var rig = new CircuitTestRig();
		try
		{
			var at = scene.Camera.WorldPosition + scene.Camera.WorldRotation.Forward * 64f;
			var screen = Screen( rig, at );
			var twin = Screen( rig, at + Vector3.Up * 60 );
			screen.RefreshPlanes();
			check.True( screen.Planes.Count == 1 && screen.PictureTexture is null, "no picture yet: only the black backing" );

			var pixels = new int[16 * 16];
			pixels[0] = 0xFF0000;
			pixels[17] = 0x00FF00;
			pixels[255] = 0x0000FF;
			Show( screen, pixels );
			if ( screen.Planes.Count != 2 || screen.PictureTexture is null ) return "expected a backing and one picture";
			var sheet = screen.Planes[1];
			var texture = screen.PictureTexture;
			check.Equal( 16, texture.Width, "a texel for each pixel" );
			check.True( Texel( screen, 0, 0, 255, 0, 0 ) && Texel( screen, 1, 1, 0, 255, 0 ) && Texel( screen, 15, 15, 0, 0, 255 ) &&
				Texel( screen, 1, 0, 0, 0, 0 ), "every pixel is in its place" );
			Show( twin, pixels );
			check.True( twin.Planes[1].Model == sheet.Model && twin.PictureTexture != texture, "screens share the sheet, not the picture" );

			var written = screen.TexelsWritten;
			screen.RefreshPlanes();
			check.Equal( written, screen.TexelsWritten, "a still picture writes nothing" );
			pixels[34] = 0xFFFFFF;
			pixels[0] = 0;
			Show( screen, pixels );
			check.Equal( written + 2, screen.TexelsWritten, "only the changed pixels are written" );
			check.True( screen.Planes[1] == sheet && screen.PictureTexture == texture, "a new picture keeps the sheet and its texture" );
			check.True( Texel( screen, 2, 2, 255, 255, 255 ) && Texel( screen, 0, 0, 0, 0, 0 ) && Texel( screen, 1, 1, 0, 255, 0 ), "the change shows" );
			check.True( Texel( twin, 0, 0, 255, 0, 0 ), "the other screen keeps its own picture" );

			var height = sheet.Position.z;
			screen.WorldPosition += Vector3.Up * 5f;
			screen.RefreshPlanes();
			check.Near( height + 5f, sheet.Position.z, 0.01f, "the picture follows the part" );
			check.Equal( written + 2, screen.TexelsWritten, "moving writes no pixels" );

			Show( screen, new[] { 0xFF0000, 0, 0, 0x00FF00 } );
			check.True( !sheet.IsValid() && screen.Planes.Count == 2 && screen.PictureTexture.Width == 2, "another resolution gets its own sheet" );
			var last = screen.Planes.ToArray();
			screen.Dark = true;
			screen.RefreshPlanes();
			check.True( screen.Planes.Count == 0 && screen.PictureTexture is null && last.All( x => !x.IsValid() ), "off lets everything go" );
			screen.Dark = false;
			screen.RefreshPlanes();
			check.Equal( 2, screen.Planes.Count, "on shows the picture again" );
			last = screen.Planes.ToArray();
			screen.Enabled = false;
			check.True( screen.PictureTexture is null && last.All( x => !x.IsValid() ), "a removed screen leaves nothing behind" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	// The picture lies on the housing's glass, so the part needs its model.
	static CircuitDigitalScreen Screen( CircuitTestRig rig, Vector3 at )
	{
		var screen = (CircuitDigitalScreen)rig.Spawn( "display.digital_screen", at );
		var renderer = screen.GameObject.GetOrAddComponent<ModelRenderer>();
		renderer.Model = CircuitLooks.Find( "display.digital_screen" ).Model();
		return screen;
	}

	static void Show( CircuitDigitalScreen screen, int[] pixels )
	{
		screen.Picture = CircuitDigitalScreen.Encode( pixels );
		screen.RefreshPlanes();
	}

	static bool Texel( CircuitDigitalScreen screen, int x, int y, int r, int g, int b )
	{
		var texture = screen.PictureTexture;
		var found = texture.GetPixels()[y * texture.Width + x];
		return found.r == r && found.g == g && found.b == b;
	}
}
