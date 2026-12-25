/// <summary>
/// A host game may name Circuit's keys or turn one off; without one, Circuit keeps its own. The game's
/// answer comes before a key the player changed, which stays saved.
/// </summary>
public static class CircuitGameKeysTests
{
	static readonly string[] Ids = { "help", "wire_keep", "wire_next", "wire_close" };
	static readonly string[] Defaults = { CircuitHelpKey.Fallback, "k", "l", "j" };
	static readonly string[] Changed = { "f2", "f3", "f4", "f6" };

	public static string Run()
	{
		var check = new CircuitCheck();
		var hooks = CircuitGameKeyHooks.State();
		var before = hooks.Game;
		// The player's own saved keys, put back at the end.
		var help = Read( CircuitHelpKey.File );
		var wire = Read( CircuitWireKeys.File );
		var game = new CircuitTestGameKeys();
		try
		{
			hooks.Game = null;
			Write( CircuitHelpKey.File, null );
			Write( CircuitWireKeys.File, null );
			Expect( check, Defaults, "no game, nothing changed" );
			foreach ( var id in Ids ) check.True( hooks.Get( id ) is null, id + ": no game says nothing" );

			hooks.Game = game;
			Expect( check, Defaults, "a game that says nothing" );
			game.Key = "f7";
			Expect( check, new[] { "f7", "f7", "f7", "f7" }, "the game's key" );
			game.Key = "";
			Expect( check, new[] { "", "", "", "" }, "turned off by the game" );
			check.Equal( 0, CircuitHelpKey.Hints().Count(), "the tools do not list a guide key that is off" );

			hooks.Game = null;
			check.True( CircuitHelpKey.Rebind( Changed[0] ), "the player changes the guide key" );
			for ( var i = 0; i < CircuitWireKeys.All.Length; i++ )
				check.True( CircuitWireKeys.Rebind( CircuitWireKeys.All[i], Changed[i + 1] ), "the player changes " + Ids[i + 1] );
			Reload();
			Expect( check, Changed, "the player's saved keys, no game" );
			hooks.Game = game;
			game.Key = null;
			Expect( check, Changed, "the player's saved keys, a game that says nothing" );
			game.Key = "f7";
			Expect( check, new[] { "f7", "f7", "f7", "f7" }, "the game's key comes before the player's saved one" );
			check.True( CircuitHelpKey.FromGame() && CircuitWireKeys.All.All( x => CircuitWireKeys.FromGame( x ) ), "the game decides all four" );
			check.True( !CircuitHelpKey.Rebind( "f8" ) && CircuitWireKeys.All.All( x => !CircuitWireKeys.Rebind( x, "f8" ) ), "and they cannot be changed meanwhile" );
			game.Key = "";
			Expect( check, new[] { "", "", "", "" }, "the player's saved keys, turned off by the game" );
			check.Equal( CircuitHelpKey.Name(), CircuitWireKeys.Name( CircuitWireKeys.Keep ), "both show a key that is off the same way" );
			game.Key = "mouse1";
			Expect( check, Changed, "the player's saved keys, an unusable key from the game" );
			game.Key = null;
			Expect( check, Changed, "the player's saved keys are back when the game says nothing" );
			hooks.Game = null;
			Reload();
			Expect( check, Changed, "and still saved with no game" );
		}
		finally
		{
			hooks.Game = before;
			Write( CircuitHelpKey.File, help );
			Write( CircuitWireKeys.File, wire );
		}
		return check.Result();
	}

	static void Expect( CircuitCheck check, string[] keys, string what )
	{
		check.Equal( keys[0], CircuitHelpKey.Current(), Ids[0] + ": " + what );
		for ( var i = 0; i < CircuitWireKeys.All.Length; i++ )
			check.Equal( keys[i + 1], CircuitWireKeys.Current( CircuitWireKeys.All[i] ), Ids[i + 1] + ": " + what );
	}

	static string Read( string file ) => FileSystem.Data.FileExists( file ) ? FileSystem.Data.ReadAllText( file ) : null;

	static void Write( string file, string text )
	{
		if ( text is null )
		{
			if ( FileSystem.Data.FileExists( file ) ) FileSystem.Data.DeleteFile( file );
		}
		else
		{
			FileSystem.Data.CreateDirectory( "circuit" );
			FileSystem.Data.WriteAllText( file, text );
		}
		Reload();
	}

	static void Reload()
	{
		CircuitHelpKey.Reload();
		CircuitWireKeys.Reload();
	}
}

public sealed class CircuitTestGameKeys : CircuitGameKeys
{
	public string Key { get; set; }
	public override string Get( string id ) => Key;
}
