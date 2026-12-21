public sealed class CircuitWire
{
	/// <summary>Input combination mode. All wires on the input must agree.</summary>
	[Property]
	public int Combine { get; set; }

	// Distinguish replacements with the same endpoints during host confirmation.
	public Guid ResetId { get; set; } = Guid.NewGuid();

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
	/// Only the current data-only schema is accepted.
	/// </summary>
	[Property]
	public int Format { get; set; }

	/// <summary>Read only to detect and refuse obsolete per-wire carriers.</summary>
	[Property]
	public GameObject Link { get; set; }

	[Property]
	public CircuitRoute Route { get; set; }

	/// <summary>At save time, an edge input may have a live sibling after a disabled source.</summary>
	public static bool HasActiveSource( List<CircuitWire> wires, string input )
	{
		foreach ( var wire in wires )
			if ( wire is not null && string.Equals( wire.Input, input, StringComparison.OrdinalIgnoreCase ) &&
				wire.IsLive && wire.Source.Active ) return true;
		return false;
	}

	public bool IsLive => Format == 1 && Link is null && Source.IsValid() && !Source.GameObject.IsDestroyed;
}
