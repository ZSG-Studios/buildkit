//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// A compiled expression: its type, known at compile time, and the closure that computes it.
/// </summary>
public sealed class CircuitChipExpr
{
	/// <summary>
	/// The type of the value <see cref="Run"/> gives.
	/// </summary>
	public CircuitChipType Type { get; set; }

	/// <summary>
	/// Computes the value.
	/// </summary>
	public System.Func<CircuitChipFrame, object> Run { get; set; }

	/// <summary>
	/// Where the expression is, for errors.
	/// </summary>
	public CircuitChipNode Node { get; set; }

	/// <summary>
	/// A compiled expression.
	/// </summary>
	public static CircuitChipExpr Of( CircuitChipType type, System.Func<CircuitChipFrame, object> run, CircuitChipNode node )
	{
		return new CircuitChipExpr { Type = type, Run = run, Node = node };
	}
}
