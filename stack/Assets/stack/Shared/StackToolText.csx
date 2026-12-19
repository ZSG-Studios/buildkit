/// <summary>
/// Small helpers for how the Stack tool shows and cycles its direction.
/// </summary>
public static class StackToolText
{
	/// <summary>
	/// The phrase key (without '#') naming a direction.
	/// </summary>
	public static string DirectionKey( StackDirection direction )
	{
		switch ( direction )
		{
			case StackDirection.Down: return "stack.direction.down";
			case StackDirection.Front: return "stack.direction.front";
			case StackDirection.Back: return "stack.direction.back";
			case StackDirection.Left: return "stack.direction.left";
			case StackDirection.Right: return "stack.direction.right";
			default: return "stack.direction.up";
		}
	}

	/// <summary>
	/// The direction after <paramref name="direction"/>, wrapping from Right back to Up.
	/// </summary>
	public static StackDirection Next( StackDirection direction )
		=> direction == StackDirection.Right ? StackDirection.Up : (StackDirection)((int)direction + 1);
}
