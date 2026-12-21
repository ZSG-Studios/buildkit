/// <summary>Old saves retain the paint index. Straight connections need only the palette.</summary>
public static class CircuitRouteCodecTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var palette = new HashSet<Color>();
		for ( var i = 0; i < 10; i++ )
			check.True( palette.Add( CircuitRoute.Colour( i ) ), "distinct wire colour " + i );
		check.Equal( CircuitLook.Accent, CircuitRoute.Colour( 0 ), "default wire" );
		check.Equal( Color.White, CircuitRoute.Colour( 8 ), "white wire" );
		check.Equal( Color.Black, CircuitRoute.Colour( 9 ), "black wire" );
		check.Equal( CircuitLook.Accent, CircuitRoute.Colour( -1 ), "invalid saved paint" );
		check.Equal( CircuitLook.Accent, CircuitRoute.Colour( 10 ), "unknown saved paint" );
		return check.Result();
	}
}
