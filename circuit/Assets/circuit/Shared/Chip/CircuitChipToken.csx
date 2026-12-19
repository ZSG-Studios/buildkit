/// <summary>
/// One token of Chip source: its kind, its text, where it starts (1-based line and column) and
/// which characters of the source it covers.
/// </summary>
public sealed class CircuitChipToken
{
	/// <summary>
	/// What the token is.
	/// </summary>
	public CircuitChipTokenKind Kind { get; set; }

	/// <summary>
	/// The token as written (for a directive, its name without '@').
	/// </summary>
	public string Text { get; set; } = "";

	/// <summary>
	/// A string literal's text, a directive's arguments or an include's path.
	/// </summary>
	public string Value { get; set; } = "";

	/// <summary>
	/// A number literal's value.
	/// </summary>
	public double Number { get; set; }

	/// <summary>
	/// The 1-based line the token starts on.
	/// </summary>
	public int Line { get; set; }

	/// <summary>
	/// The 1-based column the token starts at.
	/// </summary>
	public int Column { get; set; }

	/// <summary>
	/// The offset of the token's first character in the source.
	/// </summary>
	public int Start { get; set; }

	/// <summary>
	/// How many source characters the token covers.
	/// </summary>
	public int Length { get; set; }

	/// <summary>
	/// Whether this is the operator or keyword <paramref name="text"/>.
	/// </summary>
	public bool Is( string text ) => (Kind == CircuitChipTokenKind.Operator || Kind == CircuitChipTokenKind.Keyword) && Text == text;

	public override string ToString() => Kind == CircuitChipTokenKind.End ? "end of file" : $"'{Text}'";
}
