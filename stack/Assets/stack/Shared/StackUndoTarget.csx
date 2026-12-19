/// <summary>
/// Where one stack's copies go in the owner's undo history: straight into the tool's undo group
/// (small stacks), or into a <see cref="StackUndoBundle"/> (big ones).
/// </summary>
public sealed class StackUndoTarget
{
	/// <summary>
	/// The tool's undo group for this stack.
	/// </summary>
	public int Group { get; set; }

	/// <summary>
	/// The stack's undo bundle, or null when the copies go into the undo entry themselves.
	/// </summary>
	public StackUndoBundle Bundle { get; set; }

	/// <summary>
	/// Whether the copies still have somewhere to go: no bundle, or one that wasn't undone. A stack whose
	/// bundle was undone stops.
	/// </summary>
	public bool IsOpen() => Bundle is null || Bundle.IsOpen();
}
