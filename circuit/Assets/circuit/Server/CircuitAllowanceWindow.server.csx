//
// Host only. Part of CircuitAllowance.
//

/// <summary>
/// One player's window in a <see cref="CircuitAllowance"/>.
/// </summary>
public sealed class CircuitAllowanceWindow
{
	/// <summary>
	/// When the window started.
	/// </summary>
	public double Start = double.NegativeInfinity;

	/// <summary>
	/// How much was used in it.
	/// </summary>
	public int Used;
}
