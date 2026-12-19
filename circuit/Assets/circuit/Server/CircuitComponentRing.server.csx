//
// Host only. A set of components that can also be walked by index.
//

/// <summary>
/// A set of components kept in a list, so the host can walk a slice of it each tick from a
/// rotating start (fair turns, sliced sweeps) without copying the whole set. Adding, removing and
/// membership are O(1): removing swaps the last entry into the gap, so the order isn't stable.
/// </summary>
public sealed class CircuitComponentRing
{
	readonly List<CircuitComponent> items = new();
	readonly Dictionary<CircuitComponent, int> index = new();

	/// <summary>
	/// How many components are in the set.
	/// </summary>
	public int Count => items.Count;

	/// <summary>
	/// The component at <paramref name="i"/> (0 to Count - 1).
	/// </summary>
	public CircuitComponent At( int i ) => items[i];

	/// <summary>
	/// Whether <paramref name="component"/> is in the set.
	/// </summary>
	public bool Contains( CircuitComponent component ) => component is not null && index.ContainsKey( component );

	/// <summary>
	/// Adds <paramref name="component"/>. Returns false when it was already there.
	/// </summary>
	public bool Add( CircuitComponent component )
	{
		if ( component is null || index.ContainsKey( component ) ) return false;

		index[component] = items.Count;
		items.Add( component );
		return true;
	}

	/// <summary>
	/// Removes <paramref name="component"/>. Returns false when it wasn't there.
	/// </summary>
	public bool Remove( CircuitComponent component )
	{
		if ( component is null || !index.TryGetValue( component, out var at ) ) return false;

		var last = items.Count - 1;
		if ( at != last )
		{
			var moved = items[last];
			items[at] = moved;
			index[moved] = at;
		}

		items.RemoveAt( last );
		index.Remove( component );
		return true;
	}

	/// <summary>
	/// Copies up to <paramref name="count"/> components into <paramref name="into"/> (cleared
	/// first), starting at <paramref name="start"/> and wrapping round. Returns how many were copied.
	/// </summary>
	public int Slice( int start, int count, List<CircuitComponent> into )
	{
		into.Clear();
		var total = items.Count;
		if ( total == 0 || count <= 0 ) return 0;

		count = Math.Min( count, total );
		start = ((start % total) + total) % total;
		for ( var i = 0; i < count; i++ ) into.Add( items[(start + i) % total] );
		return count;
	}

	/// <summary>
	/// Empties the set.
	/// </summary>
	public void Clear()
	{
		items.Clear();
		index.Clear();
	}
}
