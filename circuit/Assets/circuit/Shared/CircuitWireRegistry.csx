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

	// One registration per component. Allocate a set only for overlapping lifetimes.
	public readonly Dictionary<Guid, CircuitComponent> Single = new();
	public readonly Dictionary<Guid, HashSet<CircuitComponent>> Overlap = new();

	/// <summary>
	/// Compact ids for bounded local Wire control visits. No frame callbacks or scene references.
	/// </summary>
	public readonly List<Guid> Ids = new();
	public readonly Dictionary<Guid, int> Index = new();
	public readonly Dictionary<Guid, CircuitWireInk> Ink = new();
	public double ToolUntil;
	public int CableSegments;

	/// <summary>
	/// The active cable views, for <see cref="CircuitWireScene"/>. Routes counts every change to one.
	/// </summary>
	public readonly List<CircuitCableView> Views = new();
	public int Routes;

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
		if ( component is null || !component.IsValid() || !component.Active ) return;

		var go = component.GameObject;
		var id = go.Id;
		if ( !state.Index.ContainsKey( id ) )
		{
			state.Index[id] = state.Ids.Count;
			state.Ids.Add( id );
		}
		else if ( state.Objects.TryGetValue( id, out var prior ) && prior == go )
		{
			// Network refresh can enable the replacement before disabling its predecessor.
			if ( state.Single.TryGetValue( id, out var first ) )
			{
				if ( first == component ) return;
				var members = new HashSet<CircuitComponent>();
				members.Add( first );
				members.Add( component );
				state.Overlap[id] = members;
				state.Single.Remove( id );
			}
			else if ( state.Overlap.TryGetValue( id, out var active ) )
			{
				if ( !active.Add( component ) ) return;
			}
			else state.Single[id] = component; // Existing root from before a script reload.
			// Only a distinct arrival invalidates the previous component's parsed paints.
			state.Ink.Remove( id );
			return;
		}
		state.Overlap.Remove( id );
		state.Single[id] = component;
		state.Ink.Remove( id );
		state.Objects[id] = go;
		state.Revision++;
	}

	/// <summary>
	/// Removes the object only when its last registered component leaves.
	/// </summary>
	public static void Forget( CircuitComponent component )
	{
		if ( component is null || !component.IsValid() ) return;

		// A replacement scene can register the same saved id before the old object leaves.
		var go = component.GameObject;
		var id = go.Id;
		if ( !state.Objects.TryGetValue( id, out var current ) || current != go ) return;
		if ( state.Single.TryGetValue( id, out var first ) )
		{
			if ( first != component ) return;
			state.Single.Remove( id );
		}
		else if ( state.Overlap.TryGetValue( id, out var members ) )
		{
			// Reuse this set across successive edits until the final member leaves.
			if ( !members.Remove( component ) || members.Count != 0 ) return;
			state.Overlap.Remove( id );
		}
		state.Objects.Remove( id );
		state.Ink.Remove( id );
		if ( state.Index.TryGetValue( id, out var index ) )
		{
			int last = state.Ids.Count - 1;
			var moved = state.Ids[last];
			state.Ids[index] = moved;
			state.Index[moved] = index;
			state.Ids.RemoveAt( last );
			state.Index.Remove( id );
		}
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
		state.Single.Clear();
		state.Overlap.Clear();
		state.Revision++;
		state.Ids.Clear();
		state.Index.Clear();
		state.Ink.Clear();
	}
}
