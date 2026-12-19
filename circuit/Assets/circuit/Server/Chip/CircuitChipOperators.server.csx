//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// Compiles Chip's operators for the types they're used with. Numbers: + - * / % ^ (power),
/// comparisons, &amp;&amp;&amp; ||| ^^ (bitwise) and &lt;&lt; &gt;&gt;; strings join with + (also with
/// numbers) and compare with == !=; vectors and angles add, subtract and scale; anything
/// compares with == != and combines with &amp; | (and their doubled forms) and !, by its truth.
/// Each operator costs one op (a string join one more per 64 characters, checked against the
/// length limit before it is built). x / 0 follows IEEE (±inf), x % 0 is 0.
/// </summary>
public static class CircuitChipOperators
{
	/// <summary>
	/// Compiles <c>a op b</c>, or fails with a type error at <paramref name="node"/>.
	/// </summary>
	public static CircuitChipExpr Binary( string op, CircuitChipExpr a, CircuitChipExpr b, CircuitChipNode node )
	{
		var l = a.Run;
		var r = b.Run;

		switch ( op )
		{
			case "&":
			case "&&":
				return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return CircuitChipValues.Bool( CircuitChipValues.IsTrue( l( f ) ) && CircuitChipValues.IsTrue( r( f ) ) ); }, node );
			case "|":
			case "||":
				return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return CircuitChipValues.Bool( CircuitChipValues.IsTrue( l( f ) ) || CircuitChipValues.IsTrue( r( f ) ) ); }, node );
			case "==":
				if ( a.Type != b.Type ) throw Mismatch( op, a, b, node );
				return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return CircuitChipValues.Bool( CircuitChipValues.Same( l( f ), r( f ) ) ); }, node );
			case "!=":
				if ( a.Type != b.Type ) throw Mismatch( op, a, b, node );
				return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return CircuitChipValues.Bool( !CircuitChipValues.Same( l( f ), r( f ) ) ); }, node );
		}

		var n = CircuitChipType.Number;
		if ( a.Type == n && b.Type == n ) return Numbers( op, l, r, a, b, node );
		if ( op == "+" && (a.Type == CircuitChipType.String || b.Type == CircuitChipType.String)
			&& (a.Type == n || a.Type == CircuitChipType.String) && (b.Type == n || b.Type == CircuitChipType.String) )
		{
			return CircuitChipExpr.Of( CircuitChipType.String, ( CircuitChipFrame f ) =>
			{
				f.Runtime.Spend( 1 );
				var left = CircuitChipValues.Text( l( f ) );
				var right = CircuitChipValues.Text( r( f ) );
				f.Runtime.SpendText( (long)left.Length + right.Length );
				return left + right;
			}, node );
		}

		if ( a.Type == CircuitChipType.Vector || b.Type == CircuitChipType.Vector ) return Vectors( op, l, r, a, b, node );
		if ( a.Type == CircuitChipType.Angle || b.Type == CircuitChipType.Angle ) return Angle( op, l, r, a, b, node );

		throw Mismatch( op, a, b, node );
	}

	/// <summary>
	/// Compiles <c>op a</c> for "-", "+" and "!".
	/// </summary>
	public static CircuitChipExpr Unary( string op, CircuitChipExpr a, CircuitChipNode node )
	{
		var x = a.Run;
		if ( op == "!" ) return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return CircuitChipValues.Bool( !CircuitChipValues.IsTrue( x( f ) ) ); }, node );
		if ( op == "+" && a.Type == CircuitChipType.Number ) return a;

		if ( op == "-" )
		{
			switch ( a.Type )
			{
				case CircuitChipType.Number: return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return -(double)x( f ); }, node );
				case CircuitChipType.Vector: return CircuitChipExpr.Of( a.Type, ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return -(Vector3)x( f ); }, node );
				case CircuitChipType.Angle:
					return CircuitChipExpr.Of( a.Type, ( CircuitChipFrame f ) =>
					{
						f.Runtime.Spend( 1 );
						var v = (Angles)x( f );
						return new Angles( -v.pitch, -v.yaw, -v.roll );
					}, node );
			}
		}

		throw CircuitChipCompileError.At( node, $"Can't use '{op}' on a {CircuitChipTypes.Name( a.Type )}" );
	}

	static CircuitChipExpr Numbers( string op, System.Func<CircuitChipFrame, object> l, System.Func<CircuitChipFrame, object> r, CircuitChipExpr a, CircuitChipExpr b, CircuitChipNode node )
	{
		switch ( op )
		{
			case "+": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (double)l( f ) + (double)r( f ); }, node );
			case "-": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (double)l( f ) - (double)r( f ); }, node );
			case "*": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (double)l( f ) * (double)r( f ); }, node );
			case "/": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (double)l( f ) / (double)r( f ); }, node );
			case "%": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return Modulo( (double)l( f ), (double)r( f ) ); }, node );
			case "^": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return Math.Pow( (double)l( f ), (double)r( f ) ); }, node );
			case "<": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return CircuitChipValues.Bool( (double)l( f ) < (double)r( f ) ); }, node );
			case ">": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return CircuitChipValues.Bool( (double)l( f ) > (double)r( f ) ); }, node );
			case "<=": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return CircuitChipValues.Bool( (double)l( f ) <= (double)r( f ) ); }, node );
			case ">=": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return CircuitChipValues.Bool( (double)l( f ) >= (double)r( f ) ); }, node );
			case "&&&": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (double)(Whole( l( f ) ) & Whole( r( f ) )); }, node );
			case "|||": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (double)(Whole( l( f ) ) | Whole( r( f ) )); }, node );
			case "^^": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (double)(Whole( l( f ) ) ^ Whole( r( f ) )); }, node );
			case "<<": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (double)(Whole( l( f ) ) << Shift( r( f ) )); }, node );
			case ">>": return Num( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (double)(Whole( l( f ) ) >> Shift( r( f ) )); }, node );
		}

		throw Mismatch( op, a, b, node );
	}

	static CircuitChipExpr Vectors( string op, System.Func<CircuitChipFrame, object> l, System.Func<CircuitChipFrame, object> r, CircuitChipExpr a, CircuitChipExpr b, CircuitChipNode node )
	{
		var v = CircuitChipType.Vector;
		var n = CircuitChipType.Number;

		if ( a.Type == v && b.Type == v )
		{
			switch ( op )
			{
				case "+": return Vec( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (Vector3)l( f ) + (Vector3)r( f ); }, node );
				case "-": return Vec( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (Vector3)l( f ) - (Vector3)r( f ); }, node );
				case "*": return Vec( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (Vector3)l( f ) * (Vector3)r( f ); }, node );
				case "/": return Vec( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (Vector3)l( f ) / (Vector3)r( f ); }, node );
			}
		}

		if ( a.Type == v && b.Type == n )
		{
			if ( op == "*" ) return Vec( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (Vector3)l( f ) * (float)(double)r( f ); }, node );
			if ( op == "/" ) return Vec( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (Vector3)l( f ) / (float)(double)r( f ); }, node );
		}

		if ( a.Type == n && b.Type == v && op == "*" ) return Vec( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return (Vector3)r( f ) * (float)(double)l( f ); }, node );

		throw Mismatch( op, a, b, node );
	}

	static CircuitChipExpr Angle( string op, System.Func<CircuitChipFrame, object> l, System.Func<CircuitChipFrame, object> r, CircuitChipExpr a, CircuitChipExpr b, CircuitChipNode node )
	{
		var t = CircuitChipType.Angle;
		var n = CircuitChipType.Number;

		if ( a.Type == t && b.Type == t )
		{
			if ( op == "+" ) return Ang( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return Add( (Angles)l( f ), (Angles)r( f ), 1 ); }, node );
			if ( op == "-" ) return Ang( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return Add( (Angles)l( f ), (Angles)r( f ), -1 ); }, node );
		}

		if ( a.Type == t && b.Type == n )
		{
			if ( op == "*" ) return Ang( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return Scale( (Angles)l( f ), (double)r( f ) ); }, node );
			if ( op == "/" ) return Ang( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return Scale( (Angles)l( f ), 1 / (double)r( f ) ); }, node );
		}

		if ( a.Type == n && b.Type == t && op == "*" ) return Ang( ( CircuitChipFrame f ) => { f.Runtime.Spend( 1 ); return Scale( (Angles)r( f ), (double)l( f ) ); }, node );

		throw Mismatch( op, a, b, node );
	}

	/// <summary>
	/// Floored modulo (the sign follows the divisor), and 0 for a zero divisor.
	/// </summary>
	public static double Modulo( double a, double b ) => b == 0 ? 0 : a - Math.Floor( a / b ) * b;

	/// <summary>
	/// <paramref name="a"/> plus <paramref name="sign"/> times <paramref name="b"/>, per axis.
	/// </summary>
	public static Angles Add( Angles a, Angles b, float sign ) => new Angles( a.pitch + sign * b.pitch, a.yaw + sign * b.yaw, a.roll + sign * b.roll );

	/// <summary>
	/// <paramref name="a"/> times <paramref name="scale"/>, per axis.
	/// </summary>
	public static Angles Scale( Angles a, double scale ) => new Angles( (float)(a.pitch * scale), (float)(a.yaw * scale), (float)(a.roll * scale) );

	static long Whole( object value )
	{
		var number = (double)value;
		if ( !double.IsFinite( number ) ) return 0;
		return (long)Math.Clamp( Math.Truncate( number ), -9.0e15, 9.0e15 );
	}

	static int Shift( object value ) => (int)Math.Clamp( Whole( value ), 0, 63 );

	static CircuitChipExpr Num( System.Func<CircuitChipFrame, object> run, CircuitChipNode node ) => CircuitChipExpr.Of( CircuitChipType.Number, run, node );

	static CircuitChipExpr Vec( System.Func<CircuitChipFrame, object> run, CircuitChipNode node ) => CircuitChipExpr.Of( CircuitChipType.Vector, run, node );

	static CircuitChipExpr Ang( System.Func<CircuitChipFrame, object> run, CircuitChipNode node ) => CircuitChipExpr.Of( CircuitChipType.Angle, run, node );

	static CircuitChipCompileError Mismatch( string op, CircuitChipExpr a, CircuitChipExpr b, CircuitChipNode node )
	{
		return CircuitChipCompileError.At( node, $"Can't use '{op}' on a {CircuitChipTypes.Name( a.Type )} and a {CircuitChipTypes.Name( b.Type )}" );
	}
}
