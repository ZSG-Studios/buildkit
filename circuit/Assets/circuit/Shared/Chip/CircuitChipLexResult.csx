/// <summary>
/// What <see cref="CircuitChipLexer.Lex"/> gives back: the tokens (always ending with an End
/// token) and any problems found.
/// </summary>
public sealed class CircuitChipLexResult
{
	/// <summary>
	/// The tokens in order, ending with <see cref="CircuitChipTokenKind.End"/>.
	/// </summary>
	public List<CircuitChipToken> Tokens { get; set; } = new();

	/// <summary>
	/// Problems such as an unfinished string or an unknown character.
	/// </summary>
	public List<CircuitChipDiagnostic> Diagnostics { get; set; } = new();

	/// <summary>
	/// Whether the source lexed without problems.
	/// </summary>
	public bool Ok => Diagnostics.Count == 0;
}
