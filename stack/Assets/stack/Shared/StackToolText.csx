/// <summary>
/// Small helpers for how the Stack tool shows and cycles its direction. Scripts can't fill in phrase
/// tokens, so the tool's direction goes into its input hints, one whole phrase per state, and a running
/// stack's progress is a number-only status.
/// </summary>
public static class StackToolText
{
	/// <summary>
	/// The primary-fire hint: stack, or wait while <paramref name="pending"/> copies are still to come.
	/// </summary>
	public static string StackHint( int pending ) => pending > 0 ? "#stack.hint.stacking" : "#stack.hint.stack";

	/// <summary>
	/// The status readout of a running stack: copies placed out of the whole stack ("12/40"), or null
	/// when no stack is running.
	/// </summary>
	public static string Progress( int pending, int total )
	{
		if ( pending <= 0 || total <= 0 ) return null;
		return $"{Math.Max( 0, total - pending )}/{total}";
	}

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
