/// <summary>
/// How the copies in a stack are welded.
/// </summary>
public enum StackWeld
{
	/// <summary>
	/// No welds.
	/// </summary>
	[Title( "#stack.weld.none" )] None,

	/// <summary>
	/// Each copy is welded to the one before it, the first to the original.
	/// </summary>
	[Title( "#stack.weld.chain" )] Chain,

	/// <summary>
	/// Every copy is welded to the original prop.
	/// </summary>
	[Title( "#stack.weld.original" )] Original
}
