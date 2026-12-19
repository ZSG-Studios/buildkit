/// <summary>
/// Where a paste goes. The ghost on the client and the paste on the host use the same maths, so
/// what the player sees is what they get.
/// </summary>
public static class BlueprintPlacement
{
	/// <summary>
	/// The paste transform for a blueprint with <paramref name="bounds"/> aimed at <paramref name="point"/>:
	/// turned to <paramref name="yaw"/> and lifted so its lowest point rests on the aim point.
	/// </summary>
	public static Transform OnSurface( Vector3 point, float yaw, BBox bounds )
	{
		return new Transform( point + Vector3.Up * -bounds.Mins.z, Rotation.FromYaw( NormalizeYaw( yaw ) ) );
	}

	/// <summary>
	/// The copy origin for a selection made at <paramref name="point"/> facing <paramref name="yaw"/>.
	/// </summary>
	public static Transform Origin( Vector3 point, float yaw ) => new( point, Rotation.FromYaw( NormalizeYaw( yaw ) ) );

	/// <summary>
	/// True when every part of <paramref name="v"/> is a real number (not NaN or infinite).
	/// </summary>
	public static bool IsFinite( Vector3 v ) => float.IsFinite( v.x ) && float.IsFinite( v.y ) && float.IsFinite( v.z );

	/// <summary>
	/// True when <paramref name="t"/>'s position, rotation and scale are all real numbers.
	/// </summary>
	public static bool IsFinite( Transform t )
	{
		var r = t.Rotation;
		return IsFinite( t.Position ) && IsFinite( t.Scale )
			&& float.IsFinite( r.x ) && float.IsFinite( r.y ) && float.IsFinite( r.z ) && float.IsFinite( r.w );
	}

	/// <summary>
	/// True when both corners of <paramref name="box"/> are real numbers.
	/// </summary>
	public static bool IsFinite( BBox box ) => IsFinite( box.Mins ) && IsFinite( box.Maxs );

	/// <summary>
	/// <paramref name="yaw"/> wrapped into -180..180, and 0 for a value that isn't a number.
	/// </summary>
	public static float NormalizeYaw( float yaw )
	{
		if ( float.IsNaN( yaw ) || float.IsInfinity( yaw ) ) return 0f;

		yaw %= 360f;
		if ( yaw > 180f ) yaw -= 360f;
		if ( yaw < -180f ) yaw += 360f;
		return yaw;
	}
}
