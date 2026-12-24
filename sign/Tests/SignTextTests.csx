/// <summary>Placeholders fill in from the context; unknown ones stay; a name can't expand.</summary>
public static class SignTextTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var context = new SignContext
		{
			Players = 3, MaxPlayers = 64, ClockSeconds = 3600 * 13 + 60 * 5, Owner = "{players}",
			Server = "Test", Map = "flat", Number = 12.5f
		};
		check.Equal( "3/64", SignText.Resolve( "{players}/{maxplayers}", context ), "players" );
		check.Equal( "13:05", SignText.Resolve( "{time}", context ), "time" );
		check.Equal( "Test flat 12.5", SignText.Resolve( "{server} {map} {number}", context ), "server, map, number" );
		check.Equal( "{players}", SignText.Resolve( "{owner}", context ), "an owner's name isn't expanded" );
		check.Equal( "{nope}", SignText.Resolve( "{nope}", context ), "unknown stays" );
		check.Equal( "", SignText.Resolve( null, context ), "null text" );
		check.Equal( "{web}", SignText.Resolve( "{web}", context ), "without the Extender {web} stays" );
		context.Web = "{owner}";
		check.Equal( "{owner} flat {owner}", SignText.Resolve( "{web} {map} {web}", context ), "fetched text isn't expanded" );
		check.Equal( "a b", SignWeb.Line( " a\nb \n" ), "fetched text is one line" );
		check.Equal( SignWeb.Chars, SignWeb.Line( new string( 'x', 500 ) ).Length, "fetched text is cut" );
		var design = SignDesign.Default();
		design.Web = " https://example.com/a ";
		check.Equal( "https://example.com/a", SignDesign.Read( design.Write() ).Web, "the address is saved" );
		check.Equal( "23:59", SignText.Clock( -1 ), "clock wraps" );
		return check.Result();
	}
}

