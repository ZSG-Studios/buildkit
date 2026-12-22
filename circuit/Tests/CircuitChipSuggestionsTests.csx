/// <summary>Local completion must keep existing text intact and respect the Chip lexer.</summary>
public static class CircuitChipSuggestionsTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var program = "@inputs Speed:number\n@outputs Output\nOther = 2\nSp";
		var lexed = CircuitChipLexer.Lex( program, "", true );
		var prefix = CircuitChipSuggestions.Prefix( program, program.Length, lexed );
		check.Equal( "Sp", prefix, "case preserved" );
		check.True( CircuitChipSuggestions.Matches( prefix, lexed ).Contains( "Speed" ), "typed input" );
		var grouped = CircuitChipLexer.Lex( "@inputs [North\tNear]:number\n@persist [Note Next]:string" );
		check.Equal( "North|Near|Note|Next", string.Join( "|", CircuitChipSuggestions.Matches( "N", grouped ) ),
			"grouped variables exclude brackets, tabs and type names" );
		check.True( CircuitChipSuggestions.Matches( "Ot", lexed ).Contains( "Other" ), "local variable" );
		check.True( CircuitChipSuggestions.Matches( "ho", lexed ).Contains( "holoCreate()" ), "function" );
		check.True( CircuitChipSuggestions.Matches( "@in", lexed ).Contains( "@inputs" ), "directive" );
		check.True( CircuitChipSuggestions.Matches( "s", lexed ).Count <= 5, "bounded menu" );
		check.True( CircuitChipSuggestions.Matches( "", lexed ).Count == 0, "no empty completion" );
		var voice = CircuitChipSuggestions.Matches( "voice", CircuitChipLexer.Lex( CircuitChipSamples.Voice ) );
		check.Equal( "voiceCommand()|voiceMatched()", string.Join( "|", voice ), "voice entries remain visible without bare duplicates" );
		check.True( voice.All( x => CircuitChipSuggestions.Disabled( x ) == CircuitVoice.Pending ) &&
			!CircuitChipSuggestions.Disabled( "holoCreate()" ), "only voice completions follow pending status" );
		check.Equal( "", Prefix( "Speed", 2 ), "middle of a name" );
		check.Equal( "", Prefix( "# ho", 4 ), "line comment" );
		check.Equal( "", Prefix( "#[ ho ]#", 5 ), "block comment" );
		check.Equal( "", Prefix( "\"ho\"", 3 ), "string literal" );
		check.Equal( "", Prefix( "1.234", 5 ), "number" );
		check.Equal( "#inc", Prefix( "#inc", 4 ), "include prefix" );
		check.Equal( "@ou", Prefix( "@ou", 3 ), "output prefix" );
		return check.Result();
	}

	static string Prefix( string text, int caret )
	{
		return CircuitChipSuggestions.Prefix( text, caret, CircuitChipLexer.Lex( text, "", true ) );
	}
}
