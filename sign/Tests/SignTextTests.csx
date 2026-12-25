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
		check.Equal( "- flat -", SignText.Resolve( "{web} {map} {web}", context ), "a screen saved with {web} shows a dash" );
		var old = SignDesign.Default().Write().Replace( "\"lines\"", "\"web\":\"https://example.com/a\",\"lines\"" );
		check.Equal( "Hello", SignDesign.Read( old )?.Lines[0].Text, "a design saved with a web address still loads" );
		check.Equal( "23:59", SignText.Clock( -1 ), "clock wraps" );
		return check.Result();
	}
}

