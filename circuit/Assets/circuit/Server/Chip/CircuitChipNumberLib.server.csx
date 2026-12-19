//
// Host only. Chip library: numbers.
//

/// <summary>
/// Number functions: rounding, roots, logarithms, min/max/clamp, trigonometry in degrees (and
/// radians with an r suffix), constants, random numbers, linear interpolation and bit operations.
/// </summary>
public static class CircuitChipNumberLib
{
	const double ToRadians = 3.14159265358979323846 / 180;

	/// <summary>
	/// Adds the number functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "abs", "n", "n", ( r, a ) => Math.Abs( N( a, 0 ) ) );
		t.Fn( "ceil", "n", "n", ( r, a ) => Math.Ceiling( N( a, 0 ) ) );
		t.Fn( "floor", "n", "n", ( r, a ) => Math.Floor( N( a, 0 ) ) );
		t.Fn( "round", "n", "n", ( r, a ) => Math.Round( N( a, 0 ), MidpointRounding.AwayFromZero ) );
		t.Fn( "round", "nn", "n", ( r, a ) => Math.Round( N( a, 0 ), (int)Math.Clamp( N( a, 1 ), 0, 15 ), MidpointRounding.AwayFromZero ) );
		t.Fn( "int", "n", "n", ( r, a ) => Math.Truncate( N( a, 0 ) ) );
		t.Fn( "frac", "n", "n", ( r, a ) => N( a, 0 ) - Math.Truncate( N( a, 0 ) ) );
		t.Fn( "sqrt", "n", "n", ( r, a ) => Math.Sqrt( N( a, 0 ) ) );
		t.Fn( "cbrt", "n", "n", ( r, a ) => Math.Cbrt( N( a, 0 ) ) );
		t.Fn( "exp", "n", "n", ( r, a ) => Math.Exp( N( a, 0 ) ) );
		t.Fn( "ln", "n", "n", ( r, a ) => Math.Log( N( a, 0 ) ) );
		t.Fn( "log2", "n", "n", ( r, a ) => Math.Log2( N( a, 0 ) ) );
		t.Fn( "log10", "n", "n", ( r, a ) => Math.Log10( N( a, 0 ) ) );
		t.Fn( "log", "nn", "n", ( r, a ) => Math.Log( N( a, 0 ), N( a, 1 ) ) );
		t.Fn( "mod", "nn", "n", ( r, a ) => CircuitChipOperators.Modulo( N( a, 0 ), N( a, 1 ) ) );
		t.Fn( "min", "nn", "n", ( r, a ) => Math.Min( N( a, 0 ), N( a, 1 ) ) );
		t.Fn( "min", "nnn", "n", ( r, a ) => Math.Min( N( a, 0 ), Math.Min( N( a, 1 ), N( a, 2 ) ) ) );
		t.Fn( "max", "nn", "n", ( r, a ) => Math.Max( N( a, 0 ), N( a, 1 ) ) );
		t.Fn( "max", "nnn", "n", ( r, a ) => Math.Max( N( a, 0 ), Math.Max( N( a, 1 ), N( a, 2 ) ) ) );
		t.Fn( "clamp", "nnn", "n", ( r, a ) => Clamp( N( a, 0 ), N( a, 1 ), N( a, 2 ) ) );
		t.Fn( "inrange", "nnn", "n", ( r, a ) => CircuitChipValues.Bool( N( a, 0 ) >= N( a, 1 ) && N( a, 0 ) <= N( a, 2 ) ) );
		t.Fn( "sign", "n", "n", ( r, a ) => (double)Math.Sign( N( a, 0 ) ) );
		t.Fn( "lerp", "nnn", "n", ( r, a ) => N( a, 0 ) + (N( a, 1 ) - N( a, 0 )) * N( a, 2 ) );
		t.Fn( "isnan", "n", "n", ( r, a ) => CircuitChipValues.Bool( double.IsNaN( N( a, 0 ) ) ) );
		t.Fn( "isinf", "n", "n", ( r, a ) => CircuitChipValues.Bool( double.IsInfinity( N( a, 0 ) ) ) );

		t.Fn( "pi", "", "n", ( r, a ) => Math.PI );
		t.Fn( "e", "", "n", ( r, a ) => Math.E );
		t.Fn( "inf", "", "n", ( r, a ) => double.PositiveInfinity );
		t.Fn( "toRad", "n", "n", ( r, a ) => N( a, 0 ) * ToRadians );
		t.Fn( "toDeg", "n", "n", ( r, a ) => N( a, 0 ) / ToRadians );

		t.Fn( "sin", "n", "n", ( r, a ) => Math.Sin( N( a, 0 ) * ToRadians ) );
		t.Fn( "cos", "n", "n", ( r, a ) => Math.Cos( N( a, 0 ) * ToRadians ) );
		t.Fn( "tan", "n", "n", ( r, a ) => Math.Tan( N( a, 0 ) * ToRadians ) );
		t.Fn( "asin", "n", "n", ( r, a ) => Math.Asin( Math.Clamp( N( a, 0 ), -1, 1 ) ) / ToRadians );
		t.Fn( "acos", "n", "n", ( r, a ) => Math.Acos( Math.Clamp( N( a, 0 ), -1, 1 ) ) / ToRadians );
		t.Fn( "atan", "n", "n", ( r, a ) => Math.Atan( N( a, 0 ) ) / ToRadians );
		t.Fn( "atan", "nn", "n", ( r, a ) => Math.Atan2( N( a, 0 ), N( a, 1 ) ) / ToRadians );
		t.Fn( "sinr", "n", "n", ( r, a ) => Math.Sin( N( a, 0 ) ) );
		t.Fn( "cosr", "n", "n", ( r, a ) => Math.Cos( N( a, 0 ) ) );
		t.Fn( "tanr", "n", "n", ( r, a ) => Math.Tan( N( a, 0 ) ) );
		t.Fn( "asinr", "n", "n", ( r, a ) => Math.Asin( Math.Clamp( N( a, 0 ), -1, 1 ) ) );
		t.Fn( "acosr", "n", "n", ( r, a ) => Math.Acos( Math.Clamp( N( a, 0 ), -1, 1 ) ) );
		t.Fn( "atanr", "n", "n", ( r, a ) => Math.Atan( N( a, 0 ) ) );
		t.Fn( "atanr", "nn", "n", ( r, a ) => Math.Atan2( N( a, 0 ), N( a, 1 ) ) );
		t.Fn( "sinh", "n", "n", ( r, a ) => Math.Sinh( N( a, 0 ) ) );
		t.Fn( "cosh", "n", "n", ( r, a ) => Math.Cosh( N( a, 0 ) ) );
		t.Fn( "tanh", "n", "n", ( r, a ) => Math.Tanh( N( a, 0 ) ) );

		t.Fn( "random", "", "n", ( r, a ) => Game.Random.NextDouble() );
		t.Fn( "random", "n", "n", ( r, a ) => Game.Random.NextDouble() * N( a, 0 ) );
		t.Fn( "random", "nn", "n", ( r, a ) => N( a, 0 ) + Game.Random.NextDouble() * (N( a, 1 ) - N( a, 0 )) );
		t.Fn( "randint", "n", "n", ( r, a ) => RandomInt( 1, N( a, 0 ) ) );
		t.Fn( "randint", "nn", "n", ( r, a ) => RandomInt( N( a, 0 ), N( a, 1 ) ) );

		t.Fn( "bAnd", "nn", "n", ( r, a ) => (double)(Whole( a, 0 ) & Whole( a, 1 )) );
		t.Fn( "bOr", "nn", "n", ( r, a ) => (double)(Whole( a, 0 ) | Whole( a, 1 )) );
		t.Fn( "bXor", "nn", "n", ( r, a ) => (double)(Whole( a, 0 ) ^ Whole( a, 1 )) );
		t.Fn( "bNot", "n", "n", ( r, a ) => (double)~Whole( a, 0 ) );
		t.Fn( "bShl", "nn", "n", ( r, a ) => (double)(Whole( a, 0 ) << (int)Math.Clamp( Whole( a, 1 ), 0, 63 )) );
		t.Fn( "bShr", "nn", "n", ( r, a ) => (double)(Whole( a, 0 ) >> (int)Math.Clamp( Whole( a, 1 ), 0, 63 )) );
	}

	/// <summary>
	/// Argument <paramref name="i"/> as a number.
	/// </summary>
	public static double N( object[] a, int i ) => (double)a[i];

	/// <summary>
	/// <paramref name="value"/> kept between <paramref name="min"/> and <paramref name="max"/>; min wins when min &gt; max.
	/// </summary>
	public static double Clamp( double value, double min, double max ) => Math.Max( min, Math.Min( max, value ) );

	static long Whole( object[] a, int i )
	{
		var number = N( a, i );
		if ( !double.IsFinite( number ) ) return 0;
		return (long)Math.Clamp( Math.Truncate( number ), -9.0e15, 9.0e15 );
	}

	static object RandomInt( double min, double max )
	{
		if ( !double.IsFinite( min ) || !double.IsFinite( max ) ) return 0.0;

		var low = Math.Ceiling( Math.Min( min, max ) );
		var high = Math.Floor( Math.Max( min, max ) );
		if ( high < low ) return low;

		return Math.Min( high, low + Math.Floor( Game.Random.NextDouble() * (high - low + 1) ) );
	}
}
