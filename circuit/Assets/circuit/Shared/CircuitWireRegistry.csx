//
// Shared: which Circuit component objects exist on this machine, for the wire drawer.
//

/// <summary>
/// The Circuit component objects on this machine, by their object id. Every component registers
/// here when it comes on and leaves when it goes off, so the machine's <see cref="CircuitWireDrawer"/>
/// can turn a component's synced <see cref="CircuitComponent.WireSources"/> ids (its live sources)
/// back into objects and draw the wires between them — a wire is data and no object carries it.
/// Kept as a registry, not a scene walk, so drawing a hub of thousands of components costs
/// lookups, not searches.
/// </summary>
public sealed class CircuitWireRegistryState
{
	/// <summary>
	/// The registered objects, by object id.
	/// </summary>
	public readonly Dictionary<Guid, GameObject> Objects = new();

	/// <summary>
	/// This machine's wire drawer (made once, when the first component registers).
	/// </summary>
	public CircuitWireDrawer Drawer;

	public int Revision;
}

/// <summary>
/// The registry's door.
/// </summary>
public static class CircuitWireRegistry
{
	static readonly CircuitWireRegistryState state = new();

	/// <summary>
	/// The registry, for tests and diagnostics.
	/// </summary>
	public static CircuitWireRegistryState State() => state;

	/// <summary>
	/// Adds a component's object. Re-registering the same object is fine.
	/// </summary>
	public static void Register( CircuitComponent component )
	{
		if ( component is null || !component.IsValid() ) return;

		state.Objects[component.GameObject.Id] = component.GameObject;
		state.Revision++;

		// One drawer for the scene, made when the first component on this machine comes on. (On a
		// dedicated server it is made too — hidden, unsaved and unnetworked — but its update
		// returns at once: without a camera there is nothing to draw.)
		if ( !state.Drawer.IsValid() ) state.Drawer = CircuitWireDrawer.Ensure( component.GameObject.Scene );
	}

	/// <summary>
	/// Removes a component's object.
	/// </summary>
	public static void Forget( CircuitComponent component )
	{
		if ( component is null || !component.IsValid() ) return;

		// A replacement scene can register the same saved id before the old object leaves.
		var go = component.GameObject;
		if ( state.Objects.TryGetValue( go.Id, out var current ) && current == go && state.Objects.Remove( go.Id ) )
			state.Revision++;
	}

	/// <summary>
	/// The object with this id (a <c>WireSources</c> entry), or null. A miss is not remembered:
	/// the drawer retries while the id is listed.
	/// </summary>
	public static GameObject Find( Guid id ) => state.Objects.TryGetValue( id, out var go ) && go.IsValid() ? go : null;

	/// <summary>
	/// Empties the registry. Tests only.
	/// </summary>
	public static void Clear()
	{
		state.Objects.Clear();
		state.Revision++;
		state.Drawer = null;
	}
}
