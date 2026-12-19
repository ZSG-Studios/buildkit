/// <summary>
/// One player's constructs, kept on their Align tool. The host owns the real list and sends a copy
/// to the tool's owner (see <see cref="AlignConstructCodec"/>). Also holds the clicks of a pick that
/// needs more than one (midpoint, two-point line, three-point plane) until it is complete.
/// </summary>
public sealed class AlignConstructSet
{
	readonly List<AlignConstruct> items = new();
	readonly List<AlignConstruct> pending = new();

	/// <summary>
	/// The constructs in pick order. Slot numbers shown to the player are index + 1.
	/// </summary>
	public IReadOnlyList<AlignConstruct> Items => items;

	/// <summary>
	/// The clicks so far of an unfinished multi-click pick, as world-or-anchored points.
	/// </summary>
	public IReadOnlyList<AlignConstruct> Pending => pending;

	/// <summary>
	/// The pick mode the pending clicks belong to.
	/// </summary>
	public AlignPickMode PendingMode { get; private set; }

	/// <summary>
	/// Goes up on every change, so views can tell when to redraw.
	/// </summary>
	public int Version { get; private set; }

	/// <summary>
	/// How many constructs there are.
	/// </summary>
	public int Count => items.Count;

	/// <summary>
	/// Adds a construct at the end of the list.
	/// </summary>
	public void Add( AlignConstruct construct )
	{
		if ( construct is null ) return;

		items.Add( construct );
		Version++;
	}

	/// <summary>
	/// Removes the construct at <paramref name="index"/>. Out-of-range indexes do nothing. Returns
	/// whether something was removed.
	/// </summary>
	public bool RemoveAt( int index )
	{
		if ( index < 0 || index >= items.Count ) return false;

		items.RemoveAt( index );
		Version++;
		return true;
	}

	/// <summary>
	/// Removes every construct and any pending clicks.
	/// </summary>
	public void Clear()
	{
		items.Clear();
		pending.Clear();
		Version++;
	}

	/// <summary>
	/// Removes constructs whose object has gone. Returns how many were removed.
	/// </summary>
	public int Prune()
	{
		var removed = items.RemoveAll( x => !x.IsLive ) + pending.RemoveAll( x => !x.IsLive );
		if ( removed > 0 ) Version++;
		return removed;
	}

	/// <summary>
	/// Adds a click to the pending pick for <paramref name="mode"/>. Clicks left over from a different
	/// mode are dropped first. Returns how many clicks the pick now has.
	/// </summary>
	public int AddPending( AlignPickMode mode, AlignConstruct click )
	{
		if ( mode != PendingMode ) pending.Clear();

		PendingMode = mode;
		pending.Add( click );
		Version++;
		return pending.Count;
	}

	/// <summary>
	/// Drops the pending clicks.
	/// </summary>
	public void ClearPending()
	{
		if ( pending.Count == 0 ) return;

		pending.Clear();
		Version++;
	}

	/// <summary>
	/// Replaces everything with a copy received from the host.
	/// </summary>
	public void Replace( IEnumerable<AlignConstruct> constructs, AlignPickMode pendingMode, IEnumerable<AlignConstruct> pendingClicks )
	{
		items.Clear();
		items.AddRange( constructs );
		pending.Clear();
		pending.AddRange( pendingClicks );
		PendingMode = pendingMode;
		Version++;
	}

	/// <summary>
	/// Finds the construct an action should use. A <paramref name="slot"/> above zero means that slot
	/// exactly (null unless it is live and of the right kind). Zero means automatic: the first live
	/// construct of <paramref name="kind"/> that isn't <paramref name="exclude"/>.
	/// </summary>
	public AlignConstruct Resolve( AlignConstructKind kind, int slot, AlignConstruct exclude = null )
	{
		var index = ResolveIndex( kind, slot, exclude is null ? -1 : items.IndexOf( exclude ) );
		return index < 0 ? null : items[index];
	}

	/// <summary>
	/// Like <see cref="Resolve"/>, but returns the index, or -1 when nothing fits.
	/// </summary>
	public int ResolveIndex( AlignConstructKind kind, int slot, int excludeIndex = -1 )
	{
		if ( slot > 0 )
		{
			var index = slot - 1;
			if ( index >= items.Count || index == excludeIndex ) return -1;

			var item = items[index];
			return item.Kind == kind && item.IsLive ? index : -1;
		}

		for ( int i = 0; i < items.Count; i++ )
		{
			if ( i != excludeIndex && items[i].Kind == kind && items[i].IsLive ) return i;
		}

		return -1;
	}

	/// <summary>
	/// The world positions of every live point construct, in list order.
	/// </summary>
	public List<Vector3> PointPositions()
	{
		var points = new List<Vector3>();
		foreach ( var item in items )
		{
			if ( item.Kind == AlignConstructKind.Point && item.IsLive ) points.Add( item.WorldOrigin() );
		}

		return points;
	}
}
