//
// Host only. Chip library: tables.
//

/// <summary>
/// Table functions. Tables hold values of any type (other tables and arrays too) under string
/// keys; number keys are stored as their text. For each value type T there are T:t(Key) (read:
/// number, string, …) and T:setT(Key, V), with string or number keys. Plus table(), count,
/// clear, exists, remove, keys and clone. Tables never grow past MaxCollectionItems entries.
/// </summary>
public static class CircuitChipTableLib
{
	static readonly string[] codes = { "n", "s", "v", "a", "e", "r", "t" };

	/// <summary>
	/// Adds the table functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "table", "", "t", ( r, a ) => new CircuitChipTable() );

		foreach ( var code in codes )
		{
			var type = CircuitChipTypes.FromCode( code[0] ).Value;
			var name = CircuitChipTypes.Name( type );
			var suffix = char.ToUpperInvariant( name[0] ) + name.Substring( 1 );

			foreach ( var key in new[] { "s", "n" } )
			{
				t.Method( "t", name, key, code, ( r, a ) => T( a ).Get( CircuitChipValues.Text( a[1] ), type ) );
				t.Method( "t", "set" + suffix, key + code, "", ( r, a ) => { T( a ).Set( CircuitChipValues.Text( a[1] ), a[2], r.Policy.MaxCollectionItems ); return null; } );
			}
		}

		t.Method( "t", "count", "", "n", ( r, a ) => (double)T( a ).Count );
		t.Method( "t", "clear", "", "", ( r, a ) => { T( a ).Clear(); return null; } );
		t.Method( "t", "exists", "s", "n", ( r, a ) => CircuitChipValues.Bool( T( a ).Fields.ContainsKey( (string)a[1] ) ) );
		t.Method( "t", "exists", "n", "n", ( r, a ) => CircuitChipValues.Bool( T( a ).Fields.ContainsKey( CircuitChipValues.Text( a[1] ) ) ) );
		t.Method( "t", "remove", "s", "", ( r, a ) => { T( a ).Remove( (string)a[1] ); return null; } );
		t.Method( "t", "remove", "n", "", ( r, a ) => { T( a ).Remove( CircuitChipValues.Text( a[1] ) ); return null; } );
		t.Method( "t", "keys", "", "r", ( r, a ) => Keys( r, T( a ) ), 2 );
		t.Method( "t", "clone", "", "t", ( r, a ) => { r.SpendCells( T( a ).Count ); return T( a ).Clone(); }, 2 );
	}

	static CircuitChipTable T( object[] a ) => (CircuitChipTable)a[0];

	static object Keys( CircuitChipRuntime runtime, CircuitChipTable table )
	{
		runtime.Spend( table.Count / 16 );
		var array = new CircuitChipArray();
		foreach ( var key in table.Keys ) array.Items.Add( key );
		return array;
	}
}
