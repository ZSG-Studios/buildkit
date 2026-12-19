/// <summary>
/// Why the host refused a stack: a reason code (a phrase key such as <c>stack.refuse.limit</c>) and
/// the tokens its phrase needs.
/// </summary>
public sealed class StackRefusal
{
	/// <summary>
	/// The reason code, a phrase key without the leading '#'.
	/// </summary>
	public string Reason { get; set; }

	/// <summary>
	/// Values for the phrase's {tokens}, or null.
	/// </summary>
	public Dictionary<string, string> Tokens { get; set; }

	/// <summary>
	/// A refusal with no tokens.
	/// </summary>
	public static StackRefusal Of( string reason ) => new() { Reason = reason };

	/// <summary>
	/// A refusal with no line of its own: a tool action listener (Sandbox's limits, a host game's
	/// rules) cancelled the action and has already told the player why.
	/// </summary>
	public static StackRefusal Quiet() => new();

	/// <summary>
	/// A refusal whose phrase shows a limit as {max}.
	/// </summary>
	public static StackRefusal Limit( string reason, int max ) => new()
	{
		Reason = reason,
		Tokens = new Dictionary<string, string> { { "max", max.ToString() } }
	};
}
