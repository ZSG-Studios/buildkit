//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// A Chip array: a list of numbers, strings, vectors, angles and entities, indexed from 1 like
/// Expression 2. Arrays are shared by reference (assigning one to another variable doesn't copy
/// it). Reading past the end gives the type's default.
/// </summary>
public sealed class CircuitChipArray
{
	/// <summary>
	/// The entries, index 1 at position 0.
	/// </summary>
	public List<object> Items { get; set; } = new();

	/// <summary>
	/// How many entries there are.
	/// </summary>
	public int Count => Items.Count;

	/// <summary>
	/// Entry <paramref name="index"/> (1-based) if it is of <paramref name="type"/>, otherwise that type's default.
	/// </summary>
	public object Get( double index, CircuitChipType type )
	{
		var at = (int)Math.Floor( index ) - 1;
		if ( at < 0 || at >= Items.Count ) return CircuitChipValues.Default( type );

		var item = Items[at];
		return CircuitChipValues.TypeOf( item ) == type ? item : CircuitChipValues.Default( type );
	}

	/// <summary>
	/// Sets entry <paramref name="index"/> (1-based), growing the array with zeros if needed, up to
	/// <paramref name="max"/> entries. Returns false when the index is out of reach.
	/// </summary>
	public bool Set( double index, object value, int max )
	{
		if ( !double.IsFinite( index ) ) return false;

		var at = (int)Math.Floor( index ) - 1;
		if ( at < 0 || at >= max ) return false;

		while ( Items.Count <= at ) Items.Add( 0.0 );
		Items[at] = value;
		return true;
	}

	/// <summary>
	/// A shallow copy.
	/// </summary>
	public CircuitChipArray Clone() => new CircuitChipArray { Items = new List<object>( Items ) };
}
