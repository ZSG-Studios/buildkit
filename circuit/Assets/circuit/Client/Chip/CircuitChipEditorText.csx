using Sandbox.UI;

/// <summary>
/// Text helpers for the chip editor: turning a line and column into a caret position, and
/// building the coloured read-only view of a program from the lexer's tokens (a TextEntry can't
/// colour parts of its own text).
/// </summary>
public static class CircuitChipEditorText
{
	/// <summary>
	/// The most lines the coloured view shows.
	/// </summary>
	public const int MaxPreviewLines = 400;

	/// <summary>
	/// The character offset of <paramref name="line"/> and <paramref name="column"/> (both from 1)
	/// in <paramref name="text"/>, clamped to the text.
	/// </summary>
	public static int Offset( string text, int line, int column )
	{
		text ??= "";
		var offset = 0;
		for ( var current = 1; current < line && offset < text.Length; offset++ )
		{
			if ( text[offset] == '\n' ) current++;
		}

		return Math.Clamp( offset + Math.Max( 0, column - 1 ), 0, text.Length );
	}

	/// <summary>
	/// The style class of a token: "kw", "var", "fn", "num", "str", "com", "dir" or "op".
	/// </summary>
	public static string ClassOf( CircuitChipToken token )
	{
		switch ( token.Kind )
		{
			case CircuitChipTokenKind.Keyword: return "kw";
			case CircuitChipTokenKind.Variable: return "var";
			case CircuitChipTokenKind.Identifier: return "fn";
			case CircuitChipTokenKind.Number: return "num";
			case CircuitChipTokenKind.String: return "str";
			case CircuitChipTokenKind.Comment: return "com";
			case CircuitChipTokenKind.Directive:
			case CircuitChipTokenKind.Include: return "dir";
			default: return "op";
		}
	}

	/// <summary>
	/// Fills <paramref name="view"/> with <paramref name="source"/>, one row per line, each token
	/// a label with its style class.
	/// </summary>
	public static void Colour( Panel view, string source )
	{
		view.DeleteChildren( true );

		var lexed = CircuitChipLexer.Lex( source, "", true );
		var classes = new string[source.Length];
		foreach ( var token in lexed.Tokens )
		{
			if ( token.Kind == CircuitChipTokenKind.End ) continue;

			var style = ClassOf( token );
			for ( var i = token.Start; i < token.Start + token.Length && i < classes.Length; i++ ) classes[i] = style;
		}

		var lines = 0;
		var row = view.AddChild<Panel>( "line" );
		var start = 0;
		for ( var i = 0; i <= source.Length; i++ )
		{
			var atEnd = i == source.Length;
			if ( !atEnd && source[i] != '\n' && classes[i] == classes[start] ) continue;

			if ( i > start ) row.AddChild<Label>( classes[start] ?? "plain" ).Text = source.Substring( start, i - start );
			if ( atEnd ) break;

			if ( source[i] == '\n' )
			{
				if ( ++lines >= MaxPreviewLines ) break;
				row = view.AddChild<Panel>( "line" );
				start = i + 1;
			}
			else
			{
				start = i;
			}
		}
	}
}
