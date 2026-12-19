//
// Host only. Chip library: strings.
//

/// <summary>
/// String methods and functions, Expression 2 style: positions start at 1, sub() takes a start
/// and an end (inclusive), find() gives 0 when nothing matches. Results longer than the
/// policy's MaxStringLength stop the chip.
/// </summary>
public static class CircuitChipStringLib
{
	/// <summary>
	/// Adds the string functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Method( "s", "length", "", "n", ( r, a ) => (double)S( a, 0 ).Length );
		t.Method( "s", "upper", "", "s", ( r, a ) => S( a, 0 ).ToUpperInvariant() );
		t.Method( "s", "lower", "", "s", ( r, a ) => S( a, 0 ).ToLowerInvariant() );
		t.Method( "s", "sub", "n", "s", ( r, a ) => Sub( S( a, 0 ), N( a, 1 ), S( a, 0 ).Length ) );
		t.Method( "s", "sub", "nn", "s", ( r, a ) => Sub( S( a, 0 ), N( a, 1 ), N( a, 2 ) ) );
		t.Method( "s", "left", "n", "s", ( r, a ) => Sub( S( a, 0 ), 1, N( a, 1 ) ) );
		t.Method( "s", "right", "n", "s", ( r, a ) => Sub( S( a, 0 ), S( a, 0 ).Length - Math.Floor( N( a, 1 ) ) + 1, S( a, 0 ).Length ) );
		t.Method( "s", "index", "n", "s", ( r, a ) => Sub( S( a, 0 ), N( a, 1 ), N( a, 1 ) ) );
		t.Method( "s", "find", "s", "n", ( r, a ) => Find( S( a, 0 ), S( a, 1 ), 1 ) );
		t.Method( "s", "find", "sn", "n", ( r, a ) => Find( S( a, 0 ), S( a, 1 ), N( a, 2 ) ) );
		t.Method( "s", "replace", "ss", "s", ( r, a ) => Replace( r, S( a, 0 ), S( a, 1 ), S( a, 2 ) ), 2 );
		t.Method( "s", "trim", "", "s", ( r, a ) => S( a, 0 ).Trim() );
		t.Method( "s", "trimLeft", "", "s", ( r, a ) => S( a, 0 ).TrimStart() );
		t.Method( "s", "trimRight", "", "s", ( r, a ) => S( a, 0 ).TrimEnd() );
		t.Method( "s", "reverse", "", "s", ( r, a ) => new string( S( a, 0 ).Reverse().ToArray() ) );
		t.Method( "s", "repeat", "n", "s", ( r, a ) => Repeat( r, S( a, 0 ), N( a, 1 ) ), 2 );
		t.Method( "s", "explode", "s", "r", ( r, a ) => Explode( r, S( a, 0 ), S( a, 1 ) ), 3 );
		t.Method( "s", "startsWith", "s", "n", ( r, a ) => CircuitChipValues.Bool( S( a, 0 ).StartsWith( S( a, 1 ), StringComparison.Ordinal ) ) );
		t.Method( "s", "endsWith", "s", "n", ( r, a ) => CircuitChipValues.Bool( S( a, 0 ).EndsWith( S( a, 1 ), StringComparison.Ordinal ) ) );
		t.Method( "s", "toNumber", "", "n", ( r, a ) => ToNumber( S( a, 0 ), 10 ) );
		t.Method( "s", "toNumber", "n", "n", ( r, a ) => ToNumber( S( a, 0 ), N( a, 1 ) ) );
		t.Method( "s", "toByte", "", "n", ( r, a ) => S( a, 0 ).Length > 0 ? (double)S( a, 0 )[0] : -1.0 );
		t.Method( "s", "toByte", "n", "n", ( r, a ) => Byte( S( a, 0 ), N( a, 1 ) ) );

		t.Fn( "toNumber", "s", "n", ( r, a ) => ToNumber( S( a, 0 ), 10 ) );
		t.Fn( "toChar", "n", "s", ( r, a ) => Char( N( a, 0 ) ) );
		t.Fn( "toByte", "s", "n", ( r, a ) => S( a, 0 ).Length > 0 ? (double)S( a, 0 )[0] : -1.0 );
		t.Fn( "format", "s...", "s", ( r, a ) => Format( r, a ), 2 );
	}

	static string S( object[] a, int i ) => (string)a[i];

	static double N( object[] a, int i ) => (double)a[i];

	/// <summary>
	/// Characters <paramref name="start"/> to <paramref name="end"/> (1-based, inclusive). A
	/// negative position counts from the end.
	/// </summary>
	public static string Sub( string text, double start, double end )
	{
		if ( !double.IsFinite( start ) || !double.IsFinite( end ) ) return "";

		var length = text.Length;
		var from = (long)Math.Floor( start );
		var to = (long)Math.Floor( end );
		if ( from < 0 ) from = length + from + 1;
		if ( to < 0 ) to = length + to + 1;
		from = Math.Max( 1, from );
		to = Math.Min( length, to );
		if ( from > to ) return "";

		return text.Substring( (int)from - 1, (int)(to - from + 1) );
	}

	static object Find( string text, string needle, double start )
	{
		if ( !double.IsFinite( start ) ) return 0.0;

		var from = (int)Math.Clamp( Math.Floor( start ), 1, text.Length + 1 ) - 1;
		var at = text.IndexOf( needle, from, StringComparison.Ordinal );
		return (double)(at + 1);
	}

	static object Replace( CircuitChipRuntime runtime, string text, string find, string with )
	{
		if ( find.Length == 0 ) return text;

		var count = 0;
		for ( var at = text.IndexOf( find, StringComparison.Ordinal ); at >= 0; at = text.IndexOf( find, at + find.Length, StringComparison.Ordinal ) ) count++;
		Check( runtime, text.Length + (long)count * (with.Length - find.Length) );
		runtime.Spend( count / 16 );

		return text.Replace( find, with, StringComparison.Ordinal );
	}

	static object Repeat( CircuitChipRuntime runtime, string text, double times )
	{
		if ( !double.IsFinite( times ) || times < 1 || text.Length == 0 ) return "";

		var count = (long)Math.Floor( times );
		Check( runtime, text.Length * count );
		runtime.Spend( (int)(text.Length * count / 64) );
		return string.Concat( Enumerable.Repeat( text, (int)count ) );
	}

	static object Explode( CircuitChipRuntime runtime, string text, string separator )
	{
		var array = new CircuitChipArray();
		var parts = separator.Length == 0 ? text.Select( x => x.ToString() ).ToArray() : text.Split( separator );
		runtime.Spend( parts.Length / 4 );

		foreach ( var part in parts )
		{
			if ( array.Count >= runtime.Policy.MaxCollectionItems ) break;
			array.Items.Add( part );
		}

		return array;
	}

	static object ToNumber( string text, double radix )
	{
		text = text.Trim();
		if ( radix == 10 )
		{
			return double.TryParse( text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value ) && double.IsFinite( value ) ? value : 0.0;
		}

		if ( !double.IsFinite( radix ) || radix < 2 || radix > 36 || text.Length == 0 || text.Length > 64 ) return 0.0;

		var negative = text.StartsWith( "-" );
		if ( negative ) text = text.Substring( 1 );

		double result = 0;
		foreach ( var c in text.ToLowerInvariant() )
		{
			var digit = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'z' ? c - 'a' + 10 : 99;
			if ( digit >= radix ) return 0.0;
			result = result * radix + digit;
		}

		return negative ? -result : result;
	}

	static object Byte( string text, double index )
	{
		if ( !double.IsFinite( index ) ) return -1.0;

		var at = (int)Math.Floor( index ) - 1;
		return at >= 0 && at < text.Length ? (double)text[at] : -1.0;
	}

	static object Char( double code )
	{
		if ( !double.IsFinite( code ) || code < 1 || code > 0xFFFF ) return "";
		return ((char)(int)code).ToString();
	}

	static object Format( CircuitChipRuntime runtime, object[] a )
	{
		var pattern = S( a, 0 );
		var text = new System.Text.StringBuilder();
		var next = 1;

		for ( var i = 0; i < pattern.Length; i++ )
		{
			if ( pattern[i] == '%' && i + 1 < pattern.Length )
			{
				var code = pattern[++i];
				if ( code == '%' ) text.Append( '%' );
				else if ( next < a.Length ) text.Append( CircuitChipValues.Text( a[next++] ) );
			}
			else
			{
				text.Append( pattern[i] );
			}

			if ( text.Length > runtime.Policy.MaxStringLength ) Check( runtime, text.Length );
		}

		return text.ToString();
	}

	/// <summary>
	/// Stops the chip when a string of <paramref name="length"/> would be too long.
	/// </summary>
	public static void Check( CircuitChipRuntime runtime, long length )
	{
		if ( length > runtime.Policy.MaxStringLength ) runtime.Fail( $"String longer than {runtime.Policy.MaxStringLength} characters" );
	}
}
