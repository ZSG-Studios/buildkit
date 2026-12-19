//
// Host only. Chip library: arrays.
//

/// <summary>
/// Array functions. Arrays hold numbers, strings, vectors, angles and entities, indexed from 1.
/// For each element type T (Number, String, Vector, Angle, Entity) there are R:pushT(V),
/// R:popT(), R:t(I) (read: number, string, …), R:setT(I, V), R:insertT(I, V) and R:removeT(I).
/// Plus array(...), count, clear, exists, remove, clone, add, reverse, concat, sum, min and max.
/// Arrays never grow past the policy's MaxCollectionItems.
/// </summary>
public static class CircuitChipArrayLib
{
	static readonly string[] codes = { "n", "s", "v", "a", "e" };

	/// <summary>
	/// Adds the array functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "array", "...", "r", ( r, a ) => Make( r, a ), 2 );

		foreach ( var code in codes )
		{
			var type = CircuitChipTypes.FromCode( code[0] ).Value;
			var name = CircuitChipTypes.Name( type );
			var suffix = char.ToUpperInvariant( name[0] ) + name.Substring( 1 );

			t.Method( "r", "push" + suffix, code, "", ( r, a ) => Push( r, R( a ), a[1] ) );
			t.Method( "r", "pop" + suffix, "", code, ( r, a ) => Pop( R( a ), type ) );
			t.Method( "r", name, "n", code, ( r, a ) => R( a ).Get( (double)a[1], type ) );
			t.Method( "r", "set" + suffix, "n" + code, "", ( r, a ) => { Store( r, R( a ), (double)a[1], a[2] ); return null; } );
			t.Method( "r", "insert" + suffix, "n" + code, "", ( r, a ) => Insert( r, R( a ), (double)a[1], a[2] ), 2 );
			t.Method( "r", "remove" + suffix, "n", code, ( r, a ) => Remove( R( a ), (double)a[1], type ), 2 );
		}

		t.Method( "r", "count", "", "n", ( r, a ) => (double)R( a ).Count );
		t.Method( "r", "clear", "", "", ( r, a ) => { R( a ).Items.Clear(); return null; } );
		t.Method( "r", "exists", "n", "n", ( r, a ) => CircuitChipValues.Bool( Index( R( a ), (double)a[1] ) >= 0 ) );
		t.Method( "r", "remove", "n", "", ( r, a ) => { Remove( R( a ), (double)a[1], CircuitChipType.Number ); return null; }, 2 );
		t.Method( "r", "clone", "", "r", ( r, a ) => Clone( r, R( a ) ), 2 );
		t.Method( "r", "add", "r", "r", ( r, a ) => Add( r, R( a ), (CircuitChipArray)a[1] ), 2 );
		t.Method( "r", "reverse", "", "r", ( r, a ) => { var copy = Clone( r, R( a ) ); copy.Items.Reverse(); return copy; }, 2 );
		t.Method( "r", "concat", "", "s", ( r, a ) => Concat( r, R( a ), "" ), 2 );
		t.Method( "r", "concat", "s", "s", ( r, a ) => Concat( r, R( a ), (string)a[1] ), 2 );
		t.Method( "r", "sum", "", "n", ( r, a ) => Numbers( R( a ) ).Sum(), 2 );
		t.Method( "r", "min", "", "n", ( r, a ) => Numbers( R( a ) ).DefaultIfEmpty( 0 ).Min(), 2 );
		t.Method( "r", "max", "", "n", ( r, a ) => Numbers( R( a ) ).DefaultIfEmpty( 0 ).Max(), 2 );
	}

	static CircuitChipArray R( object[] a ) => (CircuitChipArray)a[0];

	static IEnumerable<double> Numbers( CircuitChipArray array ) => array.Items.OfType<double>();

	static int Index( CircuitChipArray array, double index )
	{
		if ( !double.IsFinite( index ) ) return -1;

		var at = (int)Math.Floor( index ) - 1;
		return at >= 0 && at < array.Count ? at : -1;
	}

	static object Make( CircuitChipRuntime runtime, object[] items )
	{
		var array = new CircuitChipArray();
		foreach ( var item in items )
		{
			if ( item is CircuitChipArray || item is CircuitChipTable ) runtime.Fail( "Arrays can't hold arrays or tables (use a table)" );
			if ( array.Count < runtime.Policy.MaxCollectionItems ) array.Items.Add( item );
		}

		return array;
	}

	static object Push( CircuitChipRuntime runtime, CircuitChipArray array, object value )
	{
		if ( array.Count < runtime.Policy.MaxCollectionItems ) array.Items.Add( value );
		return null;
	}

	static object Pop( CircuitChipArray array, CircuitChipType type )
	{
		if ( array.Count == 0 ) return CircuitChipValues.Default( type );

		var value = array.Get( array.Count, type );
		array.Items.RemoveAt( array.Count - 1 );
		return value;
	}

	static object Insert( CircuitChipRuntime runtime, CircuitChipArray array, double index, object value )
	{
		if ( !double.IsFinite( index ) || array.Count >= runtime.Policy.MaxCollectionItems ) return null;

		var at = (int)Math.Floor( index ) - 1;
		if ( at < 0 || at > array.Count ) return null;

		array.Items.Insert( at, value );
		return null;
	}

	static object Remove( CircuitChipArray array, double index, CircuitChipType type )
	{
		var at = Index( array, index );
		if ( at < 0 ) return CircuitChipValues.Default( type );

		var value = array.Get( at + 1, type );
		array.Items.RemoveAt( at );
		return value;
	}

	/// <summary>
	/// Sets entry <paramref name="index"/> of <paramref name="array"/> (R[I] = V and R:setT),
	/// paying for the zeros a write past the end adds (one op per 16) before they are added.
	/// </summary>
	public static void Store( CircuitChipRuntime runtime, CircuitChipArray array, double index, object value )
	{
		if ( !double.IsFinite( index ) ) return;

		var max = runtime.Policy.MaxCollectionItems;
		var growth = Math.Min( Math.Floor( index ), max ) - array.Count;
		if ( growth > 0 ) runtime.SpendCells( (long)growth );
		array.Set( index, value, max );
	}

	/// <summary>
	/// A copy of <paramref name="array"/>, paid for (one op per 16 entries) before it is made.
	/// </summary>
	static CircuitChipArray Clone( CircuitChipRuntime runtime, CircuitChipArray array )
	{
		runtime.SpendCells( array.Count );
		return array.Clone();
	}

	static object Add( CircuitChipRuntime runtime, CircuitChipArray first, CircuitChipArray second )
	{
		runtime.SpendCells( Math.Min( (long)first.Count + second.Count, runtime.Policy.MaxCollectionItems ) );
		var result = first.Clone();
		foreach ( var item in second.Items )
		{
			if ( result.Count >= runtime.Policy.MaxCollectionItems ) break;
			result.Items.Add( item );
		}

		return result;
	}

	static object Concat( CircuitChipRuntime runtime, CircuitChipArray array, string separator )
	{
		runtime.Spend( array.Count / 8 );
		var parts = array.Items.Select( x => CircuitChipValues.Text( x ) ).ToList();
		var length = (long)separator.Length * Math.Max( 0, parts.Count - 1 );
		foreach ( var part in parts ) length += part.Length;

		runtime.SpendText( length );
		return string.Join( separator, parts );
	}
}
