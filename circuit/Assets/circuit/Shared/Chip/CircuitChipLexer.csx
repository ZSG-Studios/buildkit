/// <summary>
/// Turns Chip source into tokens. Pure: no engine calls, so the editor can use it for syntax
/// colouring and the host for compiling.
///
/// Expression 2 conventions: '#' starts a line comment, '#[' … ']#' is a block comment,
/// '#include "path"' includes a file, '@name rest of line' is a directive, names starting with
/// a capital letter are variables and names starting with a small letter are functions or types.
/// </summary>
public static class CircuitChipLexer
{
	static readonly HashSet<string> keywords = new()
	{
		"if", "elseif", "else", "while", "do", "for", "foreach", "break", "continue",
		"function", "return", "switch", "case", "default", "local", "event"
	};

	// Longest first, so "&&&" wins over "&&" and "&".
	static readonly string[] operators =
	{
		"&&&", "|||",
		"+=", "-=", "*=", "/=", "%=", "^=", "++", "--", "==", "!=", "<=", ">=", "<<", ">>",
		"&&", "||", "^^", "?:", "->",
		"+", "-", "*", "/", "%", "^", "<", ">", "=", "!", "?", ":", ",", ";", "(", ")", "[", "]", "{", "}", "$", "~", "&", "|"
	};

	/// <summary>
	/// Whether <paramref name="word"/> is a reserved word.
	/// </summary>
	public static bool IsKeyword( string word ) => keywords.Contains( word );

	/// <summary>
	/// Lexes <paramref name="source"/>. Problems are reported against <paramref name="file"/>.
	/// With <paramref name="keepComments"/>, comments are kept as tokens (for colouring).
	/// </summary>
	public static CircuitChipLexResult Lex( string source, string file = "", bool keepComments = false )
	{
		var result = new CircuitChipLexResult();
		source ??= "";

		var i = 0;
		var line = 1;
		var lineStart = 0;

		while ( i < source.Length )
		{
			var c = source[i];

			if ( c == '\n' )
			{
				i++;
				line++;
				lineStart = i;
				continue;
			}

			if ( char.IsWhiteSpace( c ) )
			{
				i++;
				continue;
			}

			var start = i;
			var column = i - lineStart + 1;
			var startLine = line;

			if ( c == '#' )
			{
				if ( i + 1 < source.Length && source[i + 1] == '[' )
				{
					var close = source.IndexOf( "]#", i + 2, StringComparison.Ordinal );
					var end = close < 0 ? source.Length : close + 2;
					if ( close < 0 ) result.Diagnostics.Add( CircuitChipDiagnostic.At( file, startLine, column, "Unfinished block comment (missing ]#)" ) );

					for ( var k = i; k < end; k++ )
					{
						if ( source[k] == '\n' )
						{
							line++;
							lineStart = k + 1;
						}
					}

					i = end;
					if ( keepComments ) result.Tokens.Add( Token( CircuitChipTokenKind.Comment, source, start, i, startLine, column ) );
					continue;
				}

				var lineEnd = LineEnd( source, i );
				var text = source.Substring( i, lineEnd - i );
				if ( text.StartsWith( "#include", StringComparison.Ordinal ) && (text.Length == 8 || !char.IsLetterOrDigit( text[8] )) )
				{
					i = LexInclude( source, i + 8, lineEnd, file, startLine, column, start, result );
					continue;
				}

				i = lineEnd;
				if ( keepComments ) result.Tokens.Add( Token( CircuitChipTokenKind.Comment, source, start, i, startLine, column ) );
				continue;
			}

			if ( c == '@' )
			{
				var nameEnd = i + 1;
				while ( nameEnd < source.Length && char.IsLetterOrDigit( source[nameEnd] ) ) nameEnd++;

				var lineEnd = LineEnd( source, i );
				var token = Token( CircuitChipTokenKind.Directive, source, start, lineEnd, startLine, column );
				token.Text = source.Substring( i + 1, nameEnd - i - 1 );
				token.Value = StripComment( source.Substring( nameEnd, lineEnd - nameEnd ) ).Trim();
				if ( token.Text.Length == 0 ) result.Diagnostics.Add( CircuitChipDiagnostic.At( file, startLine, column, "Expected a directive name after '@'" ) );

				result.Tokens.Add( token );
				i = lineEnd;
				continue;
			}

			if ( char.IsDigit( c ) || (c == '.' && i + 1 < source.Length && char.IsDigit( source[i + 1] )) )
			{
				i = LexNumber( source, i, file, startLine, column, result );
				continue;
			}

			if ( c == '"' )
			{
				i = LexString( source, i, file, ref line, ref lineStart, result );
				continue;
			}

			if ( char.IsLetter( c ) || c == '_' )
			{
				var end = i;
				while ( end < source.Length && (char.IsLetterOrDigit( source[end] ) || source[end] == '_') ) end++;

				var word = source.Substring( i, end - i );
				var kind = keywords.Contains( word ) ? CircuitChipTokenKind.Keyword
					: char.IsUpper( word[0] ) ? CircuitChipTokenKind.Variable
					: CircuitChipTokenKind.Identifier;

				result.Tokens.Add( Token( kind, source, start, end, startLine, column ) );
				i = end;
				continue;
			}

			var op = MatchOperator( source, i );
			if ( op is not null )
			{
				i += op.Length;
				result.Tokens.Add( Token( CircuitChipTokenKind.Operator, source, start, i, startLine, column ) );
				continue;
			}

			result.Diagnostics.Add( CircuitChipDiagnostic.At( file, startLine, column, $"Unexpected character '{c}'" ) );
			i++;
		}

		result.Tokens.Add( new CircuitChipToken { Kind = CircuitChipTokenKind.End, Line = line, Column = i - lineStart + 1, Start = i } );
		return result;
	}

	static CircuitChipToken Token( CircuitChipTokenKind kind, string source, int start, int end, int line, int column )
	{
		return new CircuitChipToken
		{
			Kind = kind,
			Text = source.Substring( start, end - start ),
			Line = line,
			Column = column,
			Start = start,
			Length = end - start
		};
	}

	static int LineEnd( string source, int from )
	{
		var end = source.IndexOf( '\n', from );
		return end < 0 ? source.Length : end;
	}

	static string StripComment( string text )
	{
		var hash = text.IndexOf( '#' );
		return hash < 0 ? text : text.Substring( 0, hash );
	}

	static string MatchOperator( string source, int at )
	{
		foreach ( var op in operators )
		{
			if ( string.CompareOrdinal( source, at, op, 0, op.Length ) == 0 ) return op;
		}

		return null;
	}

	static int LexInclude( string source, int from, int lineEnd, string file, int line, int column, int start, CircuitChipLexResult result )
	{
		var rest = source.Substring( from, lineEnd - from ).Trim();
		var token = Token( CircuitChipTokenKind.Include, source, start, lineEnd, line, column );

		if ( rest.Length < 2 || rest[0] != '"' || rest.IndexOf( '"', 1 ) < 0 )
		{
			result.Diagnostics.Add( CircuitChipDiagnostic.At( file, line, column, "Expected a quoted path after #include" ) );
			return lineEnd;
		}

		token.Value = rest.Substring( 1, rest.IndexOf( '"', 1 ) - 1 );
		result.Tokens.Add( token );
		return lineEnd;
	}

	static int LexNumber( string source, int i, string file, int line, int column, CircuitChipLexResult result )
	{
		var start = i;
		double value = 0;
		var ok = true;

		if ( source[i] == '0' && i + 1 < source.Length && (source[i + 1] == 'x' || source[i + 1] == 'X' || source[i + 1] == 'b' || source[i + 1] == 'B') )
		{
			var hex = source[i + 1] == 'x' || source[i + 1] == 'X';
			i += 2;
			var digits = i;
			var radix = hex ? 16 : 2;
			while ( i < source.Length && Digit( source[i] ) >= 0 && Digit( source[i] ) < radix )
			{
				value = value * radix + Digit( source[i] );
				i++;
			}

			ok = i > digits;
		}
		else
		{
			while ( i < source.Length && char.IsDigit( source[i] ) ) i++;
			if ( i < source.Length && source[i] == '.' && i + 1 < source.Length && char.IsDigit( source[i + 1] ) )
			{
				i++;
				while ( i < source.Length && char.IsDigit( source[i] ) ) i++;
			}

			if ( i < source.Length && (source[i] == 'e' || source[i] == 'E') )
			{
				var save = i;
				i++;
				if ( i < source.Length && (source[i] == '+' || source[i] == '-') ) i++;
				if ( i < source.Length && char.IsDigit( source[i] ) )
				{
					while ( i < source.Length && char.IsDigit( source[i] ) ) i++;
				}
				else
				{
					i = save;
				}
			}

			ok = double.TryParse( source.Substring( start, i - start ), System.Globalization.NumberStyles.Float,
				System.Globalization.CultureInfo.InvariantCulture, out value );
		}

		if ( i < source.Length && (char.IsLetter( source[i] ) || source[i] == '_') )
		{
			ok = false;
			while ( i < source.Length && (char.IsLetterOrDigit( source[i] ) || source[i] == '_') ) i++;
		}

		var token = Token( CircuitChipTokenKind.Number, source, start, i, line, column );
		token.Number = ok && double.IsFinite( value ) ? value : 0;
		if ( !ok ) result.Diagnostics.Add( CircuitChipDiagnostic.At( file, line, column, $"Malformed number '{token.Text}'" ) );

		result.Tokens.Add( token );
		return i;
	}

	static int Digit( char c )
	{
		if ( c >= '0' && c <= '9' ) return c - '0';
		if ( c >= 'a' && c <= 'f' ) return c - 'a' + 10;
		if ( c >= 'A' && c <= 'F' ) return c - 'A' + 10;
		return -1;
	}

	static int LexString( string source, int i, string file, ref int line, ref int lineStart, CircuitChipLexResult result )
	{
		var start = i;
		var startLine = line;
		var column = i - lineStart + 1;
		var text = new System.Text.StringBuilder();
		i++;

		var closed = false;
		while ( i < source.Length )
		{
			var c = source[i];
			if ( c == '"' )
			{
				closed = true;
				i++;
				break;
			}

			if ( c == '\n' )
			{
				line++;
				lineStart = i + 1;
			}

			if ( c == '\\' && i + 1 < source.Length )
			{
				var next = source[i + 1];
				switch ( next )
				{
					case 'n': text.Append( '\n' ); break;
					case 't': text.Append( '\t' ); break;
					case 'r': text.Append( '\r' ); break;
					case '0': text.Append( '\0' ); break;
					case '"': text.Append( '"' ); break;
					case '\\': text.Append( '\\' ); break;
					default:
						text.Append( '\\' );
						text.Append( next );
						break;
				}

				if ( next == '\n' )
				{
					line++;
					lineStart = i + 2;
				}

				i += 2;
				continue;
			}

			text.Append( c );
			i++;
		}

		if ( !closed ) result.Diagnostics.Add( CircuitChipDiagnostic.At( file, startLine, column, "Unfinished string (missing \")" ) );

		var token = Token( CircuitChipTokenKind.String, source, start, i, startLine, column );
		token.Value = text.ToString();
		result.Tokens.Add( token );
		return i;
	}
}
