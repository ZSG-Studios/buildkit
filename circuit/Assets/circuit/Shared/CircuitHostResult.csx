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
	/// The object the action made (a spawned component's object, or a wiring click's undo token),
	/// if any.
	/// </summary>
	public GameObject Object { get; set; }

	/// <summary>
	/// Whether <see cref="Object"/> was made by this call: for a wire, whether the undo token is a
	/// new one (the tool puts a new token in the player's undo; a click group that already had one
	/// records onto it without a new entry).
	/// </summary>
	public bool New { get; set; }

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

	/// <summary>
	/// A success that made <paramref name="made"/>, freshly (<see cref="New"/>) or by recording
	/// onto something that was already there.
	/// </summary>
	public static CircuitHostResult Done( GameObject made, bool isNew ) => new() { Object = made, New = isNew };
}
