//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// What a compiled statement tells the block running it: carry on, or leave because of a
/// break, continue or return.
/// </summary>
public static class CircuitChipFlow
{
	/// <summary>Carry on with the next statement.</summary>
	public const int Next = 0;

	/// <summary>Leave the innermost loop or switch.</summary>
	public const int Break = 1;

	/// <summary>Go to the next round of the innermost loop.</summary>
	public const int Continue = 2;

	/// <summary>Leave the function (the value is in the frame).</summary>
	public const int Return = 3;
}
