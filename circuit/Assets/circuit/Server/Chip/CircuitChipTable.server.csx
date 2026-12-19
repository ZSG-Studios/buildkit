//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// A Chip table: values of any type under string keys, in insertion order. Number keys are
/// stored as their text ("1"). Tables are shared by reference. Reading a missing key, or a key
/// holding another type, gives the type's default.
/// </summary>
public sealed class CircuitChipTable
{
	/// <summary>
	/// The values by key.
	/// </summary>
	public Dictionary<string, object> Fields { get; set; } = new( StringComparer.Ordinal );

	/// <summary>
	/// The keys in insertion order.
	/// </summary>
	public List<string> Keys { get; set; } = new();

	/// <summary>
	/// How many entries there are.
	/// </summary>
	public int Count => Keys.Count;

	/// <summary>
	/// The value under <paramref name="key"/> if it is of <paramref name="type"/>, otherwise that type's default.
	/// </summary>
	public object Get( string key, CircuitChipType type )
	{
		if ( key is null || !Fields.TryGetValue( key, out var value ) ) return CircuitChipValues.Default( type );
		return CircuitChipValues.TypeOf( value ) == type ? value : CircuitChipValues.Default( type );
	}

	/// <summary>
	/// Sets the value under <paramref name="key"/>. A new key is refused once the table holds
	/// <paramref name="max"/> entries. Returns whether it was stored.
	/// </summary>
	public bool Set( string key, object value, int max )
	{
		if ( value is CircuitChipTable inner && !MayHold( inner ) ) return false;
		if ( key is null ) return false;

		if ( !Fields.ContainsKey( key ) )
		{
			if ( Keys.Count >= max ) return false;
			Keys.Add( key );
		}

		Fields[key] = value;
		return true;
	}

	/// <summary>
	/// Removes <paramref name="key"/>. Returns whether it was there.
	/// </summary>
	public bool Remove( string key )
	{
		if ( key is null || !Fields.Remove( key ) ) return false;

		Keys.Remove( key );
		return true;
	}

	/// <summary>
	/// Empties the table.
	/// </summary>
	public void Clear()
	{
		Fields.Clear();
		Keys.Clear();
	}

	/// <summary>
	/// How deeply tables may hold tables.
	/// </summary>
	public const int MaxNesting = 6;

	/// <summary>
	/// The most tables one <see cref="MayHold"/> check looks at.
	/// </summary>
	public const int MaxVisits = 4096;

	/// <summary>
	/// Whether <paramref name="inner"/> may be stored in this table: it isn't this table, doesn't
	/// hold it within <see cref="MaxNesting"/> levels (no short loops), and isn't itself nested
	/// <see cref="MaxNesting"/> deep. Every walk over tables is bounded anyway (loops and deep
	/// chains can still be built from the top down, as in Expression 2); this keeps them small.
	/// </summary>
	public bool MayHold( CircuitChipTable inner )
	{
		if ( inner == this ) return false;

		var budget = new[] { MaxVisits };
		var deepest = inner.Walk( this, MaxNesting, budget );
		return deepest >= 0 && deepest < MaxNesting && budget[0] > 0;
	}

	/// <summary>
	/// How many levels of tables are inside this one (0 when none), looking at most
	/// <paramref name="limit"/> deep; -1 when <paramref name="other"/> is among them.
	/// </summary>
	int Walk( CircuitChipTable other, int limit, int[] budget )
	{
		if ( limit <= 0 ) return 0;

		var deepest = 0;
		foreach ( var value in Fields.Values )
		{
			if ( value is not CircuitChipTable table ) continue;
			if ( table == other || --budget[0] <= 0 ) return -1;

			var below = table.Walk( other, limit - 1, budget );
			if ( below < 0 ) return -1;
			deepest = Math.Max( deepest, below + 1 );
		}

		return deepest;
	}

	/// <summary>
	/// A shallow copy.
	/// </summary>
	public CircuitChipTable Clone()
	{
		return new CircuitChipTable
		{
			Fields = new Dictionary<string, object>( Fields, StringComparer.Ordinal ),
			Keys = new List<string>( Keys )
		};
	}
}
