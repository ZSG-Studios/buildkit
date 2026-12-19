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
