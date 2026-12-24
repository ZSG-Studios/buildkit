/// <summary>
/// Why the host refused a Surface request: a reason code (a phrase key such as <c>surface.refuse.rate</c>)
/// and the tokens its phrase needs.
/// </summary>
public sealed class SurfaceRefusal
{
	/// <summary>
	/// The reason code, a phrase key without the leading '#'. Null for a quiet refusal.
	/// </summary>
	public string Reason { get; set; }

	/// <summary>
	/// Values for the phrase's {tokens}, or null.
	/// </summary>
	public Dictionary<string, string> Tokens { get; set; }

	/// <summary>
	/// A refusal with no tokens.
	/// </summary>
	public static SurfaceRefusal Of( string reason ) => new() { Reason = reason };

	/// <summary>
	/// A refusal with no line of its own: a tool action listener cancelled the action and has
	/// already told the player why.
	/// </summary>
	public static SurfaceRefusal Quiet() => new();

	/// <summary>
	/// A refusal whose phrase shows a limit as {max}.
	/// </summary>
	public static SurfaceRefusal Limit( string reason, int max ) => new()
	{
		Reason = reason,
		Tokens = new Dictionary<string, string> { { "max", max.ToString() } }
	};
}
