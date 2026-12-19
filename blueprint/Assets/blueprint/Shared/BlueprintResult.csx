/// <summary>
/// What a Blueprint host hook answers: a refusal reason code, or what it did.
/// </summary>
public sealed class BlueprintResult
{
	/// <summary>
	/// A refusal reason code (phrase key), or null when the action went ahead.
	/// </summary>
	public string Reason { get; set; }

	/// <summary>
	/// How many objects the action is about: copied, held, pasted so far.
	/// </summary>
	public int Count { get; set; }

	/// <summary>
	/// The whole count where the action has one, such as the objects a paste will create.
	/// </summary>
	public int Total { get; set; }

	/// <summary>
	/// Blueprint JSON the action produced, such as a copy to send back to its player.
	/// </summary>
	public string Text { get; set; }

	/// <summary>
	/// True when the action started and carries on over the next steps, such as a copy being serialized
	/// in the Copy lane: <see cref="Count"/> of <see cref="Total"/> so far. The tool shows its progress.
	/// </summary>
	public bool Copying { get; set; }

	/// <summary>
	/// True when the action finished, such as the last chunk of an upload arriving.
	/// </summary>
	public bool Done { get; set; }

	/// <summary>
	/// True when the action was refused.
	/// </summary>
	public bool Refused => Reason is not null;

	/// <summary>
	/// A refusal with <paramref name="reason"/>.
	/// </summary>
	public static BlueprintResult Refuse( string reason ) => new() { Reason = reason };
}
