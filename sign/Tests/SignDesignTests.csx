/// <summary>A design survives its string, every value is clamped, and junk reads as nothing.</summary>
public static class SignDesignTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var design = SignDesign.Default();
		design.Lines.Clear();
		design.Lines.Add( new SignLine
		{
			Text = "a \"quoted\" line", Size = 12.5f, Color = new Color( 0.1f, 0.2f, 0.3f, 0.4f ), Font = "Roboto",
			Bold = true, Italic = true, Outline = false, OutlineColor = Color.Red, Shadow = true,
			Align = SignAlign.Right, Effect = SignEffect.Scroll
		} );
		design.Background = false;
		design.Opacity = 0.25f;
		design.Padding = 3f;
		design.Border = 1f;
		design.TwoSided = true;
		design.FaceViewer = true;
		design.Scale = 2f;
		design.ViewDistance = 900f;

		var back = SignDesign.Read( design.Write() );
		check.True( back is not null, "reads back" );
		if ( back is null ) return check.Result();
		check.Equal( design.Write(), back.Write(), "identical after a round trip" );
		var line = back.Lines[0];
		check.Equal( "a \"quoted\" line", line.Text, "text" );
		check.True( line.Bold && line.Italic && !line.Outline && line.Shadow, "flags" );
		check.Equal( SignAlign.Right, line.Align, "align" );
		check.Equal( SignEffect.Scroll, line.Effect, "effect" );
		check.Near( 0.4f, line.Color.a, 0.001f, "alpha" );
		check.True( !back.Background && back.TwoSided && back.FaceViewer, "screen flags" );

		var wild = SignDesign.Default();
		for ( var i = 0; i < 12; i++ ) wild.Lines.Add( new SignLine { Text = new string( 'x', 400 ) + "\n", Size = 9999f, Font = "a;{}", Align = (SignAlign)9 } );
		wild.Scale = float.NaN;
		wild.ViewDistance = -5f;
		wild.Opacity = 4f;
		wild.Clamp();
		check.Equal( SignDesign.MaxLines, wild.Lines.Count, "at most eight lines" );
		check.Equal( SignDesign.HardMaxChars, wild.Lines[1].Text.Length, "text is cut" );
		check.Equal( SignDesign.MaxSize, wild.Lines[1].Size, "size is clamped" );
		check.Equal( "Poppins", wild.Lines[1].Font, "an odd font name is dropped" );
		check.Equal( "Roboto", SignDesign.Read( "{\"lines\":[{\"t\":\"x\",\"f\":\"Roboto Condensed\"}]}" ).Lines[0].Font, "the dropped Roboto Condensed is drawn in Roboto" );
		check.Equal( SignAlign.Center, wild.Lines[1].Align, "unknown align" );
		check.Equal( 1f, wild.Scale, "NaN scale falls back" );
		check.Equal( SignDesign.MinViewDistance, wild.ViewDistance, "view distance floor" );
		check.Equal( 1f, wild.Opacity, "opacity ceiling" );

		check.True( SignDesign.Read( null ) is null, "null" );
		check.True( SignDesign.Read( "nonsense" ) is null, "not JSON" );
		check.True( SignDesign.Read( "{}" ) is null, "no lines" );
		check.True( SignDesign.Read( new string( ' ', SignDesign.HardMaxJson + 1 ) ) is null, "too long" );
		return check.Result();
	}
}
