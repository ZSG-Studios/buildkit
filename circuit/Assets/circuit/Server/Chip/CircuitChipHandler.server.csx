//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// A compiled event handler: its body and how many local slots it needs (parameters first).
/// </summary>
public sealed class CircuitChipHandler
{
	/// <summary>
	/// The event's name ("tick", "chat", "input", "removed").
	/// </summary>
	public string Event { get; set; }

	/// <summary>
	/// The compiled body.
	/// </summary>
	[SkipHotload] public System.Func<CircuitChipFrame, int> Body { get; set; }

	/// <summary>
	/// How many local slots a run needs.
	/// </summary>
	public int Slots { get; set; }
}
