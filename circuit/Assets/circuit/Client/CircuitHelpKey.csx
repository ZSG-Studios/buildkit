/// <summary>
/// The key that opens the guide: the host game's, or the player's own changed key, or H. A game can turn
/// it off. Where no game answers, the player rebinds it from the guide itself; it is kept on their own machine, like blueprints and
/// chip programs.
/// </summary>
public static class CircuitHelpKey
{
	public const string Fallback = "h";
	public const string File = "circuit/help_key.txt";

	// One entry, read once: the key is asked for every frame. Empty when the player has not changed it.
	static readonly List<string> cache = new();

	static string Own()
	{
		if ( cache.Count > 0 ) return cache[0];
		var saved = FileSystem.Data.FileExists( File ) ? FileSystem.Data.ReadAllText( File )?.Trim() : null;
		cache.Add( Accepts( saved ) && !string.Equals( saved, Fallback, StringComparison.OrdinalIgnoreCase ) ? saved : "" );
		return cache[0];
	}

	/// <summary>Reads the saved key again when it is next asked for.</summary>
	public static void Reload() => cache.Clear();

	/// <summary>The key that applies now. Empty when the host game has turned the guide key off.</summary>
	public static string Current()
	{
		if ( CircuitGameKeyHooks.State().Get( "help" ) is { } game ) return game;
		var own = Own();
		return own.Length > 0 ? own : Fallback;
	}

	/// <summary>Whether the host game decides this key, so the player cannot change it here.</summary>
	public static bool FromGame() => CircuitGameKeyHooks.State().Get( "help" ) is not null;

	public static string Name() => Current().Length == 0 ? CircuitSheetPhrase.Resolve( "#circuit.key.off" ) : Current().ToUpperInvariant();

	/// <summary>The entry the Circuit tools add to their key hints: the key by its current name.</summary>
	public static IEnumerable<ToolHint> Hints()
	{
		// The driver otherwise starts with the first part spawned, and a tool listing the key must
		// have it answer in an empty world too.
		CircuitHelpDriver.Ensure( Game.ActiveScene );
		if ( Current().Length == 0 ) return [];
		// The built-in caption, as a long-running editor can hold an old language file. Asked for once:
		// resolving makes a label, and the hints are read every frame.
		if ( caption.Count == 0 ) caption.Add( CircuitSheetPhrase.Resolve( "#circuit.help.hint" ) );
		return [new ToolHint( $"{Name()}: {caption[0]}", [] )];
	}

	static readonly List<string> caption = new();

	// Escape closes things and mouse buttons drive the tool: neither can be the guide key.
	public static bool Accepts( string name ) => !string.IsNullOrWhiteSpace( name ) && name.Length <= 16 &&
		!name.StartsWith( "mouse", StringComparison.OrdinalIgnoreCase ) &&
		!name.StartsWith( "mwheel", StringComparison.OrdinalIgnoreCase ) &&
		!string.Equals( name, "escape", StringComparison.OrdinalIgnoreCase );

	public static bool Rebind( string name )
	{
		if ( FromGame() || !Accepts( name ) ) return false;
		cache.Clear();
		cache.Add( name );
		FileSystem.Data.CreateDirectory( "circuit" );
		FileSystem.Data.WriteAllText( File, name );
		return true;
	}
}
