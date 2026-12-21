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
		t.Method( "s", "upper", "", "s", ( r, a ) => Built( r, S( a, 0 ).ToUpperInvariant() ) );
		t.Method( "s", "lower", "", "s", ( r, a ) => Built( r, S( a, 0 ).ToLowerInvariant() ) );
		t.Method( "s", "sub", "n", "s", ( r, a ) => Built( r, Sub( S( a, 0 ), N( a, 1 ), S( a, 0 ).Length ) ) );
		t.Method( "s", "sub", "nn", "s", ( r, a ) => Built( r, Sub( S( a, 0 ), N( a, 1 ), N( a, 2 ) ) ) );
		t.Method( "s", "left", "n", "s", ( r, a ) => Built( r, Sub( S( a, 0 ), 1, N( a, 1 ) ) ) );
		t.Method( "s", "right", "n", "s", ( r, a ) => Built( r, Sub( S( a, 0 ), S( a, 0 ).Length - Math.Floor( N( a, 1 ) ) + 1, S( a, 0 ).Length ) ) );
		t.Method( "s", "index", "n", "s", ( r, a ) => Sub( S( a, 0 ), N( a, 1 ), N( a, 1 ) ) );
		t.Method( "s", "find", "s", "n", ( r, a ) => Find( S( a, 0 ), S( a, 1 ), 1 ) );
		t.Method( "s", "find", "sn", "n", ( r, a ) => Find( S( a, 0 ), S( a, 1 ), N( a, 2 ) ) );
		t.Method( "s", "replace", "ss", "s", ( r, a ) => Replace( r, S( a, 0 ), S( a, 1 ), S( a, 2 ) ), 2 );
		t.Method( "s", "trim", "", "s", ( r, a ) => Built( r, S( a, 0 ).Trim() ) );
		t.Method( "s", "trimLeft", "", "s", ( r, a ) => Built( r, S( a, 0 ).TrimStart() ) );
		t.Method( "s", "trimRight", "", "s", ( r, a ) => Built( r, S( a, 0 ).TrimEnd() ) );
		t.Method( "s", "reverse", "", "s", ( r, a ) => Built( r, new string( S( a, 0 ).Reverse().ToArray() ) ) );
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
	/// <paramref name="text"/>, a string a function just built from another, paid for by its length.
	/// </summary>
	static string Built( CircuitChipRuntime runtime, string text )
	{
		runtime.SpendText( text.Length );
		return text;
	}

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
		runtime.SpendText( text.Length + (long)count * (with.Length - find.Length) );
		runtime.Spend( count / 16 );

		return text.Replace( find, with, StringComparison.Ordinal );
	}

	static object Repeat( CircuitChipRuntime runtime, string text, double times )
	{
		if ( !double.IsFinite( times ) || times < 1 || text.Length == 0 ) return "";

		var count = Math.Floor( times );
		var limit = runtime.Policy.MaxStringLength;
		// Reject oversized results through SpendText before narrowing or multiplying the count.
		runtime.SpendText( count > limit / text.Length ? (long)limit + 1 : text.Length * (long)count );
		return string.Concat( Enumerable.Repeat( text, (int)count ) );
	}

	/// <summary>
	/// <paramref name="text"/> split at every <paramref name="separator"/> (into characters when it's
	/// empty), at most MaxCollectionItems parts. Paid for before anything is built, and no part past
	/// the cap is built.
	/// </summary>
	static object Explode( CircuitChipRuntime runtime, string text, string separator )
	{
		var max = Math.Clamp( runtime.Policy.MaxCollectionItems, 0, int.MaxValue - 1 );
		runtime.SpendText( text.Length );

		var array = new CircuitChipArray();
		if ( max == 0 ) return array;

		if ( separator.Length == 0 )
		{
			var count = Math.Min( text.Length, max );
			runtime.Spend( count / 4 );
			for ( var i = 0; i < count; i++ ) array.Items.Add( text[i].ToString() );
			return array;
		}

		// One more part than kept: the last holds the unsplit rest, which is dropped.
		var parts = text.Split( separator, max + 1, StringSplitOptions.None );
		runtime.Spend( parts.Length / 4 );
		for ( var i = 0; i < parts.Length && i < max; i++ ) array.Items.Add( parts[i] );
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

	/// <summary>
	/// printf-style formatting: %s, %d/%i (whole numbers), %f (fixed, 6 places unless given),
	/// %x/%X (hex), %g and %%, each with optional "-" (left align), "0" (zero pad), a width and a
	/// .precision. Missing arguments leave the code out; unknown codes are kept as written.
	/// </summary>
	static object Format( CircuitChipRuntime runtime, object[] a )
	{
		var pattern = S( a, 0 );
		var text = new System.Text.StringBuilder();
		var next = 1;

		for ( var i = 0; i < pattern.Length; i++ )
		{
			if ( pattern[i] != '%' || i + 1 >= pattern.Length )
			{
				text.Append( pattern[i] );
				continue;
			}

			var start = i++;
			var left = false;
			var zero = false;
			while ( i < pattern.Length && (pattern[i] == '-' || pattern[i] == '0') )
			{
				if ( pattern[i] == '-' ) left = true; else zero = true;
				i++;
			}

			var width = Digits( pattern, ref i );
			var precision = -1;
			if ( i < pattern.Length && pattern[i] == '.' )
			{
				i++;
				precision = Digits( pattern, ref i );
			}

			if ( i >= pattern.Length )
			{
				text.Append( pattern, start, pattern.Length - start );
				break;
			}

			var code = pattern[i];
			if ( code == '%' )
			{
				text.Append( '%' );
				continue;
			}

			if ( "sdifxXg".IndexOf( code ) < 0 )
			{
				text.Append( pattern, start, i - start + 1 );
				continue;
			}

			if ( next >= a.Length ) continue;

			var piece = Piece( code, a[next++], precision );
			if ( piece.Length < width )
			{
				var pad = new string( zero && !left && code != 's' ? '0' : ' ', width - piece.Length );
				piece = left ? piece + pad : (pad[0] == '0' && piece.StartsWith( "-" ) ? "-" + pad + piece.Substring( 1 ) : pad + piece);
			}

			text.Append( piece );
			if ( text.Length > runtime.Policy.MaxStringLength ) Check( runtime, text.Length );
		}

		runtime.SpendText( text.Length );
		return text.ToString();
	}

	/// <summary>
	/// A run of up to three digits at <paramref name="i"/> as a number (0 when there are none).
	/// </summary>
	static int Digits( string pattern, ref int i )
	{
		var value = 0;
		var count = 0;
		while ( i < pattern.Length && char.IsDigit( pattern[i] ) )
		{
			if ( count++ < 3 ) value = value * 10 + (pattern[i] - '0');
			i++;
		}

		return value;
	}

	/// <summary>
	/// One formatted value.
	/// </summary>
	static string Piece( char code, object value, int precision )
	{
		var culture = System.Globalization.CultureInfo.InvariantCulture;
		if ( code == 's' || value is not double number )
		{
			var plain = CircuitChipValues.Text( value );
			return precision >= 0 && precision < plain.Length ? plain.Substring( 0, precision ) : plain;
		}

		if ( !double.IsFinite( number ) ) return CircuitChipValues.Text( number );

		if ( code == 'd' || code == 'i' ) return Math.Truncate( number ).ToString( "0", culture );
		if ( code == 'f' ) return number.ToString( "F" + Math.Min( precision < 0 ? 6 : precision, 30 ), culture );
		if ( code == 'g' ) return CircuitChipValues.Text( number );

		var whole = (long)Math.Clamp( Math.Truncate( number ), long.MinValue, long.MaxValue );
		var hex = whole.ToString( code == 'x' ? "x" : "X", culture );
		return hex;
	}


	/// <summary>
	/// Stops the chip when a string of <paramref name="length"/> would be too long.
	/// </summary>
	public static void Check( CircuitChipRuntime runtime, long length )
	{
		if ( length > runtime.Policy.MaxStringLength ) runtime.Fail( $"String longer than {runtime.Policy.MaxStringLength} characters" );
	}
}
