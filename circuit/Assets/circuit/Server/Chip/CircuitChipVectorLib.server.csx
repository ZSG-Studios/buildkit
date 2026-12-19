//
// Host only. Chip library: vectors.
//

/// <summary>
/// Vector functions: making vectors (vec), reading and changing components, length, distance,
/// dot and cross products, normalising, rotating by an angle, converting to an angle, rounding,
/// clamping and blending.
/// </summary>
public static class CircuitChipVectorLib
{
	/// <summary>
	/// Adds the vector functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "vec", "", "v", ( r, a ) => Vector3.Zero );
		t.Fn( "vec", "n", "v", ( r, a ) => new Vector3( F( a, 0 ) ) );
		t.Fn( "vec", "nnn", "v", ( r, a ) => new Vector3( F( a, 0 ), F( a, 1 ), F( a, 2 ) ) );
		t.Fn( "vec", "a", "v", ( r, a ) => { var angle = (Angles)a[0]; return new Vector3( angle.pitch, angle.yaw, angle.roll ); } );

		t.Method( "v", "x", "", "n", ( r, a ) => (double)V( a, 0 ).x );
		t.Method( "v", "y", "", "n", ( r, a ) => (double)V( a, 0 ).y );
		t.Method( "v", "z", "", "n", ( r, a ) => (double)V( a, 0 ).z );
		t.Method( "v", "setX", "n", "v", ( r, a ) => V( a, 0 ).WithX( F( a, 1 ) ) );
		t.Method( "v", "setY", "n", "v", ( r, a ) => V( a, 0 ).WithY( F( a, 1 ) ) );
		t.Method( "v", "setZ", "n", "v", ( r, a ) => V( a, 0 ).WithZ( F( a, 1 ) ) );
		t.Method( "v", "length", "", "n", ( r, a ) => (double)V( a, 0 ).Length );
		t.Method( "v", "length2", "", "n", ( r, a ) => (double)V( a, 0 ).LengthSquared );
		t.Method( "v", "distance", "v", "n", ( r, a ) => (double)V( a, 0 ).Distance( V( a, 1 ) ) );
		t.Method( "v", "distance2", "v", "n", ( r, a ) => (double)(V( a, 0 ) - V( a, 1 )).LengthSquared );
		t.Method( "v", "normalized", "", "v", ( r, a ) => V( a, 0 ).Normal );
		t.Method( "v", "dot", "v", "n", ( r, a ) => (double)V( a, 0 ).Dot( V( a, 1 ) ) );
		t.Method( "v", "cross", "v", "v", ( r, a ) => V( a, 0 ).Cross( V( a, 1 ) ) );
		t.Method( "v", "rotate", "a", "v", ( r, a ) => ((Angles)a[1]).ToRotation() * V( a, 0 ) );
		t.Method( "v", "toAngle", "", "a", ( r, a ) => Rotation.LookAt( V( a, 0 ) ).Angles() );
		t.Method( "v", "round", "", "v", ( r, a ) => Round( V( a, 0 ), 0 ) );
		t.Method( "v", "round", "n", "v", ( r, a ) => Round( V( a, 0 ), (int)Math.Clamp( (double)a[1], 0, 6 ) ) );
		t.Fn( "round", "v", "v", ( r, a ) => Round( V( a, 0 ), 0 ) );
		t.Fn( "clamp", "vvv", "v", ( r, a ) => Clamp( V( a, 0 ), V( a, 1 ), V( a, 2 ) ) );
		t.Fn( "lerp", "vvn", "v", ( r, a ) => Vector3.Lerp( V( a, 0 ), V( a, 1 ), F( a, 2 ), false ) );
	}

	static Vector3 V( object[] a, int i ) => (Vector3)a[i];

	static float F( object[] a, int i ) => (float)(double)a[i];

	static Vector3 Round( Vector3 v, int decimals )
	{
		return new Vector3(
			(float)Math.Round( v.x, decimals, MidpointRounding.AwayFromZero ),
			(float)Math.Round( v.y, decimals, MidpointRounding.AwayFromZero ),
			(float)Math.Round( v.z, decimals, MidpointRounding.AwayFromZero ) );
	}

	static Vector3 Clamp( Vector3 v, Vector3 min, Vector3 max )
	{
		return new Vector3(
			Math.Max( min.x, Math.Min( max.x, v.x ) ),
			Math.Max( min.y, Math.Min( max.y, v.y ) ),
			Math.Max( min.z, Math.Min( max.z, v.z ) ) );
	}
}
