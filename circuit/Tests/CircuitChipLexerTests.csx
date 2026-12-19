/// <summary>
/// Chip lexer: every token kind, number forms, string escapes, comments, directives, #include,
/// line and column numbers, and the errors for broken input.
/// </summary>
public static class CircuitChipLexerTests
{
	public static string Run()
	{
		var check = new CircuitCheck();

		var lexed = CircuitChipLexer.Lex( "if (A >= 2.5) { B = \"hi\\n\" } # note" );
		check.True( lexed.Ok, "simple code lexes" );
		var kinds = string.Join( " ", lexed.Tokens.Select( x => x.Kind.ToString() ) );
		check.Equal( "Keyword Operator Variable Operator Number Operator Operator Variable Operator String Operator End", kinds, "token kinds" );
		check.Equal( "hi\n", lexed.Tokens[9].Value, "string escapes are decoded" );
		check.Equal( 2.5, lexed.Tokens[4].Number, "decimal number" );
		check.Equal( 5, lexed.Tokens[2].Column, "columns count from 1" );

		check.Equal( 255.0, CircuitChipLexer.Lex( "0xFF" ).Tokens[0].Number, "hex number" );
		check.Equal( 5.0, CircuitChipLexer.Lex( "0b101" ).Tokens[0].Number, "binary number" );
		check.Equal( 1500.0, CircuitChipLexer.Lex( "1.5e3" ).Tokens[0].Number, "exponent number" );
		check.Equal( "a\t\"b\\", CircuitChipLexer.Lex( "\"a\\t\\\"b\\\\\"" ).Tokens[0].Value, "tab, quote and backslash escapes" );

		var lines = CircuitChipLexer.Lex( "A = 1\n  B = 2" );
		var b = lines.Tokens.First( x => x.Text == "B" );
		check.Equal( 2, b.Line, "second line" );
		check.Equal( 3, b.Column, "column after indent" );

		var comments = CircuitChipLexer.Lex( "A #[ block\ncomment ]# B # line\nC", "", true );
		check.Equal( 2, comments.Tokens.Count( x => x.Kind == CircuitChipTokenKind.Comment ), "comments are kept when asked" );
		check.Equal( 3, CircuitChipLexer.Lex( "A #[ x ]# B # y\nC" ).Tokens.Count( x => x.Kind == CircuitChipTokenKind.Variable ), "comments are skipped" );
		check.Equal( 3, comments.Tokens.First( x => x.Text == "C" ).Line, "block comments count lines" );

		var directive = CircuitChipLexer.Lex( "@inputs A B:vector # wired\n@name My Chip" );
		var dirs = directive.Tokens.Where( x => x.Kind == CircuitChipTokenKind.Directive ).ToList();
		check.Equal( 2, dirs.Count, "two directives" );
		check.Equal( "inputs", dirs[0].Text, "directive name" );
		check.Equal( "A B:vector", dirs[0].Value, "directive value drops its comment" );
		check.Equal( "My Chip", dirs[1].Value, "name directive keeps spaces" );

		var include = CircuitChipLexer.Lex( "#include \"lib/math\"" );
		check.Equal( CircuitChipTokenKind.Include, include.Tokens[0].Kind, "include token" );
		check.Equal( "lib/math", include.Tokens[0].Value, "include path" );

		var ops = CircuitChipLexer.Lex( "A += B &&& C ?: D -> E" ).Tokens.Where( x => x.Kind == CircuitChipTokenKind.Operator ).Select( x => x.Text );
		check.Equal( "+= &&& ?: ->", string.Join( " ", ops ), "longest operators win" );

		check.Equal( CircuitChipTokenKind.Identifier, CircuitChipLexer.Lex( "print" ).Tokens[0].Kind, "lowercase words are identifiers" );
		check.Equal( CircuitChipTokenKind.Keyword, CircuitChipLexer.Lex( "foreach" ).Tokens[0].Kind, "keywords" );
		check.True( CircuitChipLexer.IsKeyword( "elseif" ) && !CircuitChipLexer.IsKeyword( "else if" ), "IsKeyword" );

		var unterminated = CircuitChipLexer.Lex( "A = \"open" );
		check.True( !unterminated.Ok, "unterminated string is an error" );
		check.Equal( 1, unterminated.Diagnostics[0].Line, "error line" );
		check.Equal( 5, unterminated.Diagnostics[0].Column, "error column" );
		check.True( !CircuitChipLexer.Lex( "A #[ never closed" ).Ok, "unterminated block comment is an error" );
		check.True( !CircuitChipLexer.Lex( "A = 1 ` 2" ).Ok, "unknown character is an error" );
		check.Equal( "a\\qb", CircuitChipLexer.Lex( "\"a\\qb\"" ).Tokens[0].Value, "unknown escapes are kept as written" );

		return check.Result();
	}
}
