//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// A local variable: its slot in the frame and its type.
/// </summary>
public sealed class CircuitChipLocal
{
	/// <summary>
	/// The slot in <see cref="CircuitChipFrame.Locals"/>.
	/// </summary>
	public int Slot { get; set; }

	/// <summary>
	/// The variable's type.
	/// </summary>
	public CircuitChipType Type { get; set; }
}
