//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// Thrown by the parser and compiler to report a problem; caught where it can be recorded. (A
/// script exception's message doesn't survive, so the problem travels as <see cref="Diagnostic"/>.)
/// </summary>
public sealed class CircuitChipCompileError : Exception
{
	/// <summary>
	/// The problem.
	/// </summary>
	public CircuitChipDiagnostic Diagnostic { get; set; }

	/// <summary>
	/// A problem at <paramref name="node"/>.
	/// </summary>
	public static CircuitChipCompileError At( CircuitChipNode node, string message )
	{
		return new CircuitChipCompileError { Diagnostic = CircuitChipDiagnostic.At( node?.File, node?.Line ?? 0, node?.Column ?? 0, message ) };
	}

	/// <summary>
	/// A problem at <paramref name="token"/> in <paramref name="file"/>.
	/// </summary>
	public static CircuitChipCompileError At( string file, CircuitChipToken token, string message )
	{
		return new CircuitChipCompileError { Diagnostic = CircuitChipDiagnostic.At( file, token?.Line ?? 0, token?.Column ?? 0, message ) };
	}
}
