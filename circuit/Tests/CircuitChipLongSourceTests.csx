/// <summary>Checks the production lexer, completion prefix and diagnostic jump on long source.</summary>
public static class CircuitChipLongSourceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var padding = string.Concat( Enumerable.Repeat( "# padding\r\n", 420 ) );
		const string openComment = "#[ ignored ho";
		const string closeComment = "still ignored ]#";
		var source = padding + openComment + "\r\n" + closeComment + "ho\r\n \t\u00a7";
		var lexed = CircuitChipLexer.Lex( source, "", true );
		var inComment = padding.Length + openComment.Length;
		var codeStart = inComment + 2 + closeComment.Length;
		var codeCaret = codeStart + 2;

		check.Equal( "", CircuitChipSuggestions.Prefix( source, inComment, lexed ), "completion stays suppressed inside the block comment" );
		var token = lexed.Tokens.SingleOrDefault( item => item.Start == codeStart );
		check.Equal( CircuitChipTokenKind.Identifier, token?.Kind, "the lexer finds code immediately after the comment" );
		var prefix = CircuitChipSuggestions.Prefix( source, codeCaret, lexed );
		check.Equal( "ho", prefix, "the block comment terminator is outside the completion prefix" );
		check.True( CircuitChipSuggestions.Matches( prefix, lexed ).Contains( "holoCreate()" ), "code after the comment offers hologram completion" );

		var diagnostics = CircuitChipDiagnostic.Unpack( CircuitChipDiagnostic.Pack( lexed.Diagnostics ) );
		check.Equal( 1, diagnostics.Count, "only the final invalid character is diagnosed" );
		if ( diagnostics.Count == 1 )
		{
			var error = diagnostics[0];
			check.Equal( 423, error.Line, "the diagnostic retains its line beyond 400 lines" );
			check.Equal( 3, error.Column, "the diagnostic column counts the space and tab" );
			check.Equal( source.Length - 1, CircuitChipEditorText.Offset( source, error.Line, error.Column ), "jump lands on the invalid character after CRLF and a multiline comment" );
		}
		return check.Result();
	}
}
