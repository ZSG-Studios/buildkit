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
	/// How long ago (real seconds) it attached, for the migration lane's settle time
	/// (MigrateAfterSeconds).
	/// </summary>
	public RealTimeSince AttachedAge;

	/// <summary>
	/// Whether it is a chip (counted in <see cref="CircuitSystemState.ChipsByOwner"/>).
	/// </summary>
	public bool Chip;

	/// <summary>
	/// Whether it is a chip whose program runs (counted in <see cref="CircuitSystemState.RunningByOwner"/>).
	/// </summary>
	public bool Running;
}
