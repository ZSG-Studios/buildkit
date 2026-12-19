/// <summary>
/// What the host answers to an action: a refusal, or the undo marker for the change it made.
/// </summary>
public sealed class AlignActionResult
{
	/// <summary>
	/// Null when the action happened, otherwise the refusal reason code (a phrase key).
	/// </summary>
	public string Reason { get; set; }

	/// <summary>
	/// The object whose removal puts the moved object back. The tool adds it to the player's undo.
	/// </summary>
	public GameObject UndoMarker { get; set; }

	/// <summary>
	/// The undo entry's title, a phrase such as "#align.undo.move".
	/// </summary>
	public string UndoName { get; set; }

	/// <summary>
	/// The object that was moved.
	/// </summary>
	public GameObject Moved { get; set; }

	/// <summary>
	/// A refusal.
	/// </summary>
	public static AlignActionResult Refuse( string reason ) => new() { Reason = reason };
}
