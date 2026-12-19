//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// One running body (the main program, an event handler or a user function call): the chip's
/// runtime and this call's local variable slots. Compiled code is a tree of closures taking a frame.
/// </summary>
public sealed class CircuitChipFrame
{
	/// <summary>
	/// The chip's runtime (globals, quotas, libraries' state).
	/// </summary>
	public CircuitChipRuntime Runtime { get; set; }

	/// <summary>
	/// This call's local variables, by slot.
	/// </summary>
	public object[] Locals { get; set; }

	/// <summary>
	/// The value a return statement handed back.
	/// </summary>
	public object Returned { get; set; }

	/// <summary>
	/// A frame for <paramref name="runtime"/> with <paramref name="slots"/> local slots.
	/// </summary>
	public static CircuitChipFrame For( CircuitChipRuntime runtime, int slots )
	{
		return new CircuitChipFrame { Runtime = runtime, Locals = new object[Math.Max( 1, slots )] };
	}
}
