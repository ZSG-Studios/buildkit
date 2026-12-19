/// <summary>
/// A legacy Circuit wire's beam. Inert since wires became data: a wire is drawn by the client's
/// <see cref="CircuitWireDrawer"/> from the target's synced sources, and no object carries the
/// wire. Kept as a component (with its <c>From</c>/<c>To</c> properties) so saves and dupes from
/// older builds load; the migration lane removes it when it adopts the wire's old link pair.
/// </summary>
[Hide]
public sealed class CircuitWireBeam : Component
{
	/// <summary>
	/// The object of the component driving the wire (kept for old saves; unused).
	/// </summary>
	[Property]
	public GameObject From { get; set; }

	/// <summary>
	/// The object of the component the wire feeds (kept for old saves; unused).
	/// </summary>
	[Property]
	public GameObject To { get; set; }
}
