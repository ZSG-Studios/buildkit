/// <summary>
/// One Circuit wire, stored on the component it feeds (an input has at most one wire). The
/// fields are [Property], so saves and dupes keep the wire and remap its references.
/// <see cref="Link"/> is this end of the <see cref="ManualLink"/> pair that groups the two objects
/// into one contraption; destroying either end of the pair (undo, remover) ends the wire.
/// </summary>
public sealed class CircuitWire
{
	/// <summary>
	/// The id of the input this wire feeds.
	/// </summary>
	[Property]
	public string Input { get; set; }

	/// <summary>
	/// The component whose output drives the wire (a <see cref="CircuitComponent"/>). Typed as
	/// Component so this file and CircuitComponent don't depend on each other: the script host
	/// can't unload two files that do.
	/// </summary>
	[Property]
	public Component Source { get; set; }

	/// <summary>
	/// The id of the source's output.
	/// </summary>
	[Property]
	public string Output { get; set; }

	/// <summary>
	/// The target-side object of the link pair carrying this wire.
	/// </summary>
	[Property]
	public GameObject Link { get; set; }

	/// <summary>
	/// Whether the wire still works: its source and its link both exist. A destroyed link stays
	/// valid until the frame ends (undo destroys it that way), so it is checked as well.
	/// </summary>
	public bool IsLive => Source.IsValid() && Link.IsValid() && !Link.IsDestroyed;
}
