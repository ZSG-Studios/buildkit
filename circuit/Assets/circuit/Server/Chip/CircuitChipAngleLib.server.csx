//
// Host only. Chip library: angles.
//

/// <summary>
/// Angle functions: making angles (ang), reading and changing pitch, yaw and roll, direction
/// vectors (forward, right, up), normalising to -180…180, rotating one angle by another,
/// rounding and converting to a vector.
/// </summary>
public static class CircuitChipAngleLib
{
	/// <summary>
	/// Adds the angle functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "ang", "", "a", ( r, a ) => Angles.Zero );
		t.Fn( "ang", "n", "a", ( r, a ) => new Angles( F( a, 0 ), F( a, 0 ), F( a, 0 ) ) );
		t.Fn( "ang", "nnn", "a", ( r, a ) => new Angles( F( a, 0 ), F( a, 1 ), F( a, 2 ) ) );
		t.Fn( "ang", "v", "a", ( r, a ) => { var v = (Vector3)a[0]; return new Angles( v.x, v.y, v.z ); } );

		t.Method( "a", "pitch", "", "n", ( r, a ) => (double)A( a, 0 ).pitch );
		t.Method( "a", "yaw", "", "n", ( r, a ) => (double)A( a, 0 ).yaw );
		t.Method( "a", "roll", "", "n", ( r, a ) => (double)A( a, 0 ).roll );
		t.Method( "a", "setPitch", "n", "a", ( r, a ) => { var x = A( a, 0 ); return new Angles( F( a, 1 ), x.yaw, x.roll ); } );
		t.Method( "a", "setYaw", "n", "a", ( r, a ) => { var x = A( a, 0 ); return new Angles( x.pitch, F( a, 1 ), x.roll ); } );
		t.Method( "a", "setRoll", "n", "a", ( r, a ) => { var x = A( a, 0 ); return new Angles( x.pitch, x.yaw, F( a, 1 ) ); } );
		t.Method( "a", "forward", "", "v", ( r, a ) => A( a, 0 ).ToRotation().Forward );
		t.Method( "a", "right", "", "v", ( r, a ) => A( a, 0 ).ToRotation().Right );
		t.Method( "a", "up", "", "v", ( r, a ) => A( a, 0 ).ToRotation().Up );
		t.Method( "a", "rotate", "a", "a", ( r, a ) => (A( a, 0 ).ToRotation() * A( a, 1 ).ToRotation()).Angles() );
		t.Method( "a", "round", "", "a", ( r, a ) => { var x = A( a, 0 ); return new Angles( MathF.Round( x.pitch ), MathF.Round( x.yaw ), MathF.Round( x.roll ) ); } );
		t.Method( "a", "toVector", "", "v", ( r, a ) => { var x = A( a, 0 ); return new Vector3( x.pitch, x.yaw, x.roll ); } );
		t.Fn( "angnorm", "a", "a", ( r, a ) => { var x = A( a, 0 ); return new Angles( Norm( x.pitch ), Norm( x.yaw ), Norm( x.roll ) ); } );
		t.Fn( "angnorm", "n", "n", ( r, a ) => (double)Norm( F( a, 0 ) ) );
	}

	static Angles A( object[] a, int i ) => (Angles)a[i];

	static float F( object[] a, int i ) => (float)(double)a[i];

	/// <summary>
	/// <paramref name="degrees"/> brought into -180…180.
	/// </summary>
	public static float Norm( float degrees )
	{
		if ( !float.IsFinite( degrees ) ) return 0;

		var value = (degrees + 180) % 360;
		if ( value < 0 ) value += 360;
		return value - 180;
	}
}
