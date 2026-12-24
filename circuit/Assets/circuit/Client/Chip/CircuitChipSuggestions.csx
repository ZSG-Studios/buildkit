/// <summary>Local Chip completions. The host still owns compilation and validation.</summary>
public static class CircuitChipSuggestions
{
	static readonly string[] words =
	{
		"@name", "@inputs", "@outputs", "@persist", "@trigger", "#include",
		"if", "elseif", "else", "while", "do", "for", "foreach", "break", "continue",
		"function", "return", "switch", "case", "default", "local", "event",
		"number", "string", "vector", "angle", "entity", "array", "table",
		"first()", "entity()", "owner()", "exit()", "runOnTick()", "tickInterval()",
		"vec()", "ang()", "holoCreate()", "holoPos()", "holoAng()", "voiceCommand()", "voiceMatched()"
	};

	public static bool Disabled( string option ) => !CircuitVoice.Available() &&
		(option == "voiceCommand()" || option == "voiceMatched()");

	public static string Prefix( string text, int caret, CircuitChipLexResult lexed )
	{
		if ( lexed is null || caret < 1 || caret > text.Length ) return "";
		if ( caret < text.Length && Word( text[caret] ) ) return "";
		var start = caret;
		while ( start > 0 && Word( text[start - 1] ) ) start--;
		foreach ( var t in lexed.Tokens )
		{
			if ( t.Start >= caret ) break;
			if ( caret > t.Start + t.Length ) continue;
			// A directive sigil belongs to its own token. The '#' ending a block
			// comment belongs to the preceding token, even without a space before code.
			if ( start == t.Start + 1 && (text[t.Start] == '@' || text[t.Start] == '#') ) start = t.Start;
			if ( t.Kind == CircuitChipTokenKind.String || t.Kind == CircuitChipTokenKind.Number ) return "";
			if ( t.Kind == CircuitChipTokenKind.Comment && (start != t.Start || t.Text.StartsWith( "#[", StringComparison.Ordinal )) ) return "";
			if ( (t.Kind == CircuitChipTokenKind.Directive || t.Kind == CircuitChipTokenKind.Include) && t.Start != start ) return "";
		}
		return text.Substring( start, caret - start );
	}

	static bool Word( char c ) => char.IsLetterOrDigit( c ) || c == '_';

	public static List<string> Matches( string prefix, CircuitChipLexResult lexed )
	{
		var found = new List<string>();
		if ( string.IsNullOrEmpty( prefix ) || lexed is null ) return found;
		foreach ( var word in words )
		{
			if ( word != prefix && !Disabled( word ) && word.StartsWith( prefix, StringComparison.Ordinal ) ) found.Add( word );
			if ( found.Count == 5 ) return found;
		}
		foreach ( var t in lexed.Tokens )
		{
			if ( t.Kind == CircuitChipTokenKind.Variable || t.Kind == CircuitChipTokenKind.Identifier )
				Add( found, prefix, t.Text );
			else if ( t.Kind == CircuitChipTokenKind.Directive && (t.Text == "inputs" || t.Text == "outputs" || t.Text == "persist") )
			{
				// Use the same token boundaries as the host for grouped and typed declarations.
				if ( !char.IsUpper( prefix[0] ) ) continue;
				foreach ( var part in CircuitChipLexer.Lex( t.Value ).Tokens )
				{
					if ( part.Kind == CircuitChipTokenKind.Variable ) Add( found, prefix, part.Text );
					if ( found.Count == 5 ) break;
				}
			}
			if ( found.Count == 5 ) break;
		}
		return found;
	}

	static void Add( List<string> found, string prefix, string name )
	{
		if ( name.Length > prefix.Length && name.StartsWith( prefix, StringComparison.Ordinal ) &&
			!found.Contains( name ) && !found.Contains( name + "()" ) ) found.Add( name );
	}
}
