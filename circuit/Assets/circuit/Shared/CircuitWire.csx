/// <summary>
/// One Circuit wire, stored on the component it feeds (an input has at most one wire). The
/// fields are [Property], so saves and dupes keep the wire and remap its references.
/// A format-1 wire is data only: the host delivers along it and no object carries it. Its
/// <see cref="Link"/> is null. The two ends' roots are joined for the Duplicator by at most one
/// shared <see cref="ManualLink"/> pair (CircuitGrouping), or by the joints they already have.
/// A format-0 wire is a legacy wire from an older build: it rides its own link pair and is
/// migrated to data by the host a few seconds after it arrives.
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
	/// 0: a legacy wire that rides the link pair in <see cref="Link"/>. 1: a data wire, no object
	/// carries it. Old saves (and dupes of them) read as 0 and are migrated; new wires are 1.
	/// </summary>
	[Property]
	public int Format { get; set; }

	/// <summary>
	/// The target-side object of the wire's own link pair. Legacy wires (format 0) carry one;
	/// data wires keep it null. Kept for the stable [Property] name so old saves load.
	/// </summary>
	[Property]
	public GameObject Link { get; set; }

	/// <summary>
	/// Whether the wire still works: its source exists, and for a legacy wire its pair too. A
	/// destroyed source or link stays valid until the frame ends (undo destroys them that way),
	/// so both are checked as well.
	/// </summary>
	public bool IsLive => Source.IsValid() && !Source.GameObject.IsDestroyed && (Format >= 1 || (Link.IsValid() && !Link.IsDestroyed));
}
