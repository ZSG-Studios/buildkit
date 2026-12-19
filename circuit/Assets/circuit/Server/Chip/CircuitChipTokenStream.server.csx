//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// The parser's cursor over a token list: look ahead, take, and expect tokens, throwing a
/// <see cref="CircuitChipCompileError"/> with the token's position when the source is wrong.
/// </summary>
public sealed class CircuitChipTokenStream
{
	readonly List<CircuitChipToken> tokens;
	readonly string file;
	int index;
	int depth;

	/// <summary>
	/// The most script calls the parser may nest (script calls only nest 128 deep, and a breach
	/// can't be caught).
	/// </summary>
	public const int MaxDepth = 72;

	/// <summary>
	/// Starts a nested part of the parse that takes <paramref name="calls"/> script calls. Fails
	/// when the program nests too deeply.
	/// </summary>
	public void Enter( int calls )
	{
		if ( depth + calls > MaxDepth ) throw Error( "The program is nested too deeply" );
		depth += calls;
	}

	/// <summary>
	/// Finishes what <see cref="Enter"/> started.
	/// </summary>
	public void Leave( int calls ) => depth -= calls;

	/// <summary>
	/// A cursor at the start of <paramref name="tokens"/> (which must end with an End token).
	/// </summary>
	public CircuitChipTokenStream( List<CircuitChipToken> tokens, string file )
	{
		this.tokens = tokens;
		this.file = file ?? "";
	}

	/// <summary>
	/// The include path of the file being parsed.
	/// </summary>
	public string File => file;

	/// <summary>
	/// The current token.
	/// </summary>
	public CircuitChipToken Current => Peek( 0 );

	/// <summary>
	/// The token <paramref name="offset"/> ahead of the current one (the End token past the end).
	/// </summary>
	public CircuitChipToken Peek( int offset )
	{
		var at = Math.Min( index + offset, tokens.Count - 1 );
		return tokens[at];
	}

	/// <summary>
	/// The token before the current one.
	/// </summary>
	public CircuitChipToken Previous => tokens[Math.Max( 0, index - 1 )];

	/// <summary>
	/// Whether the source is used up.
	/// </summary>
	public bool AtEnd => Current.Kind == CircuitChipTokenKind.End;

	/// <summary>
	/// Takes the current token.
	/// </summary>
	public CircuitChipToken Next()
	{
		var token = Current;
		if ( index < tokens.Count - 1 ) index++;
		return token;
	}

	/// <summary>
	/// Whether the current token is the operator or keyword <paramref name="text"/>.
	/// </summary>
	public bool Is( string text ) => Current.Is( text );

	/// <summary>
	/// Whether the current token is of <paramref name="kind"/>.
	/// </summary>
	public bool Is( CircuitChipTokenKind kind ) => Current.Kind == kind;

	/// <summary>
	/// Takes the current token if it is the operator or keyword <paramref name="text"/>.
	/// </summary>
	public bool Accept( string text )
	{
		if ( !Is( text ) ) return false;

		Next();
		return true;
	}

	/// <summary>
	/// Takes the operator or keyword <paramref name="text"/>, or fails with "Expected …".
	/// </summary>
	public CircuitChipToken Expect( string text, string where = null )
	{
		if ( Is( text ) ) return Next();

		throw Error( $"Expected '{text}'{(where is null ? "" : " " + where)}, got {Current}" );
	}

	/// <summary>
	/// Takes a token of <paramref name="kind"/>, or fails with "Expected <paramref name="what"/>".
	/// </summary>
	public CircuitChipToken Expect( CircuitChipTokenKind kind, string what )
	{
		if ( Is( kind ) ) return Next();

		throw Error( $"Expected {what}, got {Current}" );
	}

	/// <summary>
	/// A problem at the current token.
	/// </summary>
	public CircuitChipCompileError Error( string message ) => CircuitChipCompileError.At( file, Current, message );
}
