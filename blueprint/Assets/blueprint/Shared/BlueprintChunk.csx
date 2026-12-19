/// <summary>
/// One piece of a copy the host sends back to its player: chunk <see cref="Index"/> of
/// <see cref="Count"/> of a blueprint <see cref="Length"/> characters long. The host queues a copy's
/// chunks and sends them at the policy's transfer rate.
/// </summary>
public sealed class BlueprintChunk
{
	/// <summary>
	/// Which chunk this is, from 0.
	/// </summary>
	public int Index { get; set; }

	/// <summary>
	/// How many chunks the whole blueprint takes.
	/// </summary>
	public int Count { get; set; }

	/// <summary>
	/// The whole blueprint's length, in characters.
	/// </summary>
	public int Length { get; set; }

	/// <summary>
	/// This chunk's text.
	/// </summary>
	public string Text { get; set; }
}
