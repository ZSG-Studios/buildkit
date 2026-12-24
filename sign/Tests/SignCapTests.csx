/// <summary>
/// The host lowers oversized text, scale and view distance to its policy, and limits how much text
/// a line shows once placeholders are filled in.
/// </summary>
public static class SignCapTests
{
	public static string Run()
	{
		var check = new SignCheck();
		SignFixture.Reset();
		var policy = SignServerHost.Policy();
		policy.MaxFontSize = 10f;
		policy.MaxScale = 2f;
		policy.MaxViewDistance = 500f;
		policy.MaxShownChars = 5;
		var prop = SignFixture.Prop( SignFixture.Origin() + Vector3.Right * 300f );
		GameObject made = null;

		try
		{
			var design = SignFixture.Design( "{server}{server}" );
			design.Lines[0].Size = 60f;
			design.Scale = 8f;
			design.ViewDistance = 9000f;
			var placed = SignServerHost.Place( SignFixture.Request( prop, design ) );
			check.True( placed.Ok(), "lowered, not refused: " + placed.Reason );
			if ( !placed.Ok() ) return check.Result();
			made = placed.Screen;

			var screen = made.GetComponent<SignScreen>();
			var shown = screen.Current();
			check.Equal( 10f, shown.Lines[0].Size, "font size" );
			check.Equal( 2f, shown.Scale, "scale" );
			check.Equal( 500f, shown.ViewDistance, "view distance" );
			check.Equal( 5, screen.ShownChars, "the screen carries the shown limit" );
			check.Equal( "abcde", SignText.Cut( "abcdefgh", screen.ShownChars ), "filled text is cut" );
			check.Equal( SignDesign.HardMaxChars, SignText.Cut( new string( 'x', 999 ), 0 ).Length, "no policy, hard cap" );

			policy.Reset();
			var huge = SignFixture.Design( new string( 'x', 128 ) );
			huge.Lines[0].Size = 64f;
			huge.Scale = 8f;
			SignServerHost.Cap( huge );
			var size = SignLayout.Size( huge );
			check.True( size.x <= policy.MaxWidth + 1f && size.y <= policy.MaxHeight + 1f, "the finished screen is limited: " + size );
		}
		finally
		{
			SignFixture.Reset();
			SignFixture.Destroy( made );
			SignFixture.Destroy( prop );
		}
		return check.Result();
	}
}
