//
// Host only. What the host remembers about one live component.
//

/// <summary>
/// The host's record of one live Circuit component, kept by <see cref="CircuitSystem"/> from
/// Attach to Detach: whose it is (counted under that owner's id) and how many of its wires were
/// counted for that owner, so per-owner counts stay O(1) to read and to keep up to date.
/// </summary>
public sealed class CircuitComponentEntry
{
	/// <summary>
	/// The owner id it is counted under (Guid.Empty: nobody's).
	/// </summary>
	public Guid Owner;

	/// <summary>
	/// How many of its wires are counted under <see cref="Owner"/>.
	/// </summary>
	public int Wires;

	/// <summary>
	/// The Circuit tick it attached in.
	/// </summary>
	public long AttachedAt;

	/// <summary>
	/// The first successful host evaluation has completed, even if no output changed.
	/// </summary>
	public bool Evaluated;

	/// <summary>
	/// Present only during a restored memory gate's unresolved first sample.
	/// </summary>
	public CircuitMemorySample Sample;

	/// <summary>
	/// Whether it is a chip (counted in <see cref="CircuitSystemState.ChipsByOwner"/>).
	/// </summary>
	public bool Chip;

	/// <summary>
	/// Whether it is a chip whose program runs (counted in <see cref="CircuitSystemState.RunningByOwner"/>).
	/// </summary>
	public bool Running;

	/// <summary>Whether it has an output that takes any value, whose kind <see cref="CircuitKindSync"/> sends.</summary>
	public bool OpenOutputs;

	/// <summary>When its kinds may be sent again, and whether its last wire went since they were.</summary>
	public double KindsDue;
	public bool KindsEmptied;
}

/// <summary>
/// Exact connections that existed at initial attachment, never saved or synced.
/// </summary>
public sealed class CircuitMemorySample
{
	public List<CircuitWire> Combined;
	public int Inputs;
	// Store / In / Increment, then Data / unused / Decrement. Reset is always bit 4.
	public CircuitWire First;
	public CircuitWire Second;
	public CircuitWire Reset;
}
