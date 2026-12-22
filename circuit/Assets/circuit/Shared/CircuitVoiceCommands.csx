/// <summary>Bounded exact command list. Only the configured index leaves the matcher.</summary>
public static class CircuitVoiceCommands
{
	public const int MaxCommands = 8;
	public const int MaxLength = 256;
	public const int MaxPhrase = 32;

	/// <summary>Read pulses only from an active microphone owned by this device's connected owner.</summary>
	public static bool Current( CircuitComponent reader, CircuitComponent mic )
	{
		if ( !Networking.IsHost || !reader.IsValid() || !reader.Active || reader.GameObject.IsDestroyed ||
			!mic.IsValid() || !mic.Active || mic.GameObject.IsDestroyed || reader.Scene != Game.ActiveScene ||
			mic.Scene != reader.Scene || mic.CatalogId != "input.microphone" ) return false;
		var owner = reader.Owner;
		return owner is not null && owner.Id != Guid.Empty && Connection.Find( owner.Id ) == owner && mic.Owner == owner;
	}

	public static bool Valid( string commands ) => Parse( commands, null, out _ ) >= 0;
	public static int Count( string commands ) => Math.Max( 0, Parse( commands, null, out _ ) );
	public static bool Contains( string commands, int index ) => index > 0 && index <= MaxCommands && index <= Count( commands );

	public static int Match( string commands, string phrase )
	{
		var key = Normalize( phrase );
		return key is not null && Parse( commands, key, out var index ) > 0 ? index : 0;
	}

	// Validate every entry, including those following a match. An empty setting disables commands.
	static int Parse( string commands, string key, out int index )
	{
		index = 0;
		if ( commands is null || commands.Length > MaxLength ) return -1;
		if ( commands.Length == 0 ) return 0;
		var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		var start = 0;
		for ( var i = 0; i <= commands.Length; i++ )
		{
			if ( i < commands.Length && commands[i] != ',' && commands[i] != '\n' && commands[i] != '\r' ) continue;
			if ( seen.Count == MaxCommands ) return -1;
			var item = Normalize( commands.Substring( start, i - start ) );
			if ( item is null || !seen.Add( item ) ) return -1;
			if ( string.Equals( item, key, StringComparison.OrdinalIgnoreCase ) ) index = seen.Count;
			if ( i + 1 < commands.Length && commands[i] == '\r' && commands[i + 1] == '\n' ) i++;
			start = i + 1;
		}
		return seen.Count;
	}

	static bool Word( char c ) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');

	static string Normalize( string phrase )
	{
		if ( string.IsNullOrEmpty( phrase ) || phrase.Length > MaxLength ) return null;
		phrase = phrase.Trim( ' ' );
		if ( phrase.Length == 0 || phrase.Length > MaxPhrase ) return null;
		for ( var i = 0; i < phrase.Length; i++ )
		{
			var c = phrase[i];
			if ( Word( c ) || c == ' ' ) continue;
			if ( (c != '-' && c != '\'') || i == 0 || i + 1 == phrase.Length ||
				!Word( phrase[i - 1] ) || !Word( phrase[i + 1] ) ) return null;
		}
		return phrase.Contains( "  " ) ? string.Join( " ", phrase.Split( ' ', StringSplitOptions.RemoveEmptyEntries ) ) : phrase;
	}
}
