/// <summary>
/// Small helpers for how the Stack tool shows and cycles its direction. Scripts can't fill in phrase
/// tokens, so the tool's live state goes into its input hints, one whole phrase per state.
/// </summary>
public static class StackToolText
{
	/// <summary>
	/// The primary-fire hint: stack, or wait while <paramref name="pending"/> copies are still to come.
	/// </summary>
	public static string StackHint( int pending ) => pending > 0 ? "#stack.hint.stacking" : "#stack.hint.stack";

	/// <summary>
	/// The secondary-fire hint, naming the current direction.
	/// </summary>
	public static string DirectionHint( StackDirection direction )
	{
		switch ( direction )
		{
			case StackDirection.Down: return "#stack.hint.direction.down";
			case StackDirection.Front: return "#stack.hint.direction.front";
			case StackDirection.Back: return "#stack.hint.direction.back";
			case StackDirection.Left: return "#stack.hint.direction.left";
			case StackDirection.Right: return "#stack.hint.direction.right";
			default: return "#stack.hint.direction.up";
		}
	}

	/// <summary>
	/// The direction after <paramref name="direction"/>, wrapping from Right back to Up.
	/// </summary>
	public static StackDirection Next( StackDirection direction )
		=> direction == StackDirection.Right ? StackDirection.Up : (StackDirection)((int)direction + 1);
}
