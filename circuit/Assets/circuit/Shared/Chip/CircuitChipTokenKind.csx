/// <summary>
/// What a <see cref="CircuitChipToken"/> is.
/// </summary>
public enum CircuitChipTokenKind
{
	/// <summary>A number literal: 12, 1.5e3, 0xFF, 0b101.</summary>
	Number,

	/// <summary>A string literal, escapes already resolved in <see cref="CircuitChipToken.Value"/>.</summary>
	String,

	/// <summary>A name starting with a capital letter: a variable.</summary>
	Variable,

	/// <summary>A name starting with a small letter: a function, method or type name.</summary>
	Identifier,

	/// <summary>A reserved word: if, while, function, …</summary>
	Keyword,

	/// <summary>Punctuation or an operator.</summary>
	Operator,

	/// <summary>A directive line: <see cref="CircuitChipToken.Text"/> is the name, <see cref="CircuitChipToken.Value"/> the rest of the line.</summary>
	Directive,

	/// <summary>#include "path": <see cref="CircuitChipToken.Value"/> is the path.</summary>
	Include,

	/// <summary>A comment. Only kept when the lexer is asked to (for syntax colouring).</summary>
	Comment,

	/// <summary>The end of the source.</summary>
	End
}
