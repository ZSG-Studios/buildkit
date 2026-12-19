/// <summary>
/// What a host action hook hands back to a tool: a refusal reason, or the object it made.
/// </summary>
public sealed class CircuitHostResult
{
	/// <summary>
	/// The refusal reason code (a phrase key), or null when the action worked.
	/// </summary>
	public string Reason { get; set; }

	/// <summary>
	/// The object the action made (a spawned component's object, or a wire's link), if any.
	/// </summary>
	public GameObject Object { get; set; }

	/// <summary>
	/// Whether the action worked.
	/// </summary>
	public bool Ok => Reason is null;

	/// <summary>
	/// A refusal with this reason code.
	/// </summary>
	public static CircuitHostResult Refuse( string reason ) => new() { Reason = reason };

	/// <summary>
	/// A success that made <paramref name="made"/>.
	/// </summary>
	public static CircuitHostResult Done( GameObject made ) => new() { Object = made };
}
