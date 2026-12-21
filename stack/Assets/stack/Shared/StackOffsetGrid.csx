/// <summary>Finite, bounded steps and offsets for the Stack settings and tool actions.</summary>
public static class StackOffsetGrid
{
	/// <summary>Use the default for missing, non-positive or non-finite preset steps.</summary>
	public static float Step( float value, float fallback, float limit )
		=> float.IsFinite( value ) && value > 0f ? Math.Min( value, limit ) : fallback;

	// Snap the magnitude so equal distances round away from zero. Keep the
	// outermost legal multiple if the step does not divide the axis limit.
	static float Axis( float value, float limit, float step )
	{
		if ( !float.IsFinite( value ) ) return 0f;
		value = Math.Clamp( value, -limit, limit );
		if ( step <= 0f || !float.IsFinite( step ) ) return value;
		var units = Math.Floor( Math.Abs( (double)value ) / step + 0.5 );
		var last = Math.Floor( (double)limit / step );
		var magnitude = (float)(Math.Min( units, last ) * step);
		return value < 0f && magnitude > 0f ? -magnitude : magnitude;
	}

	/// <summary>Normalize each distance independently. A zero step leaves the grid unlocked.</summary>
	public static Vector3 Move( Vector3 value, float step )
		=> new Vector3( Axis( value.x, StackRequest.MaxOffset, step ), Axis( value.y, StackRequest.MaxOffset, step ), Axis( value.z, StackRequest.MaxOffset, step ) );

	/// <summary>Normalize pitch, yaw and roll without wrapping the end points.</summary>
	public static Angles Rotate( Angles value, float step )
		=> new Angles( Axis( value.pitch, StackRequest.MaxAngle, step ), Axis( value.yaw, StackRequest.MaxAngle, step ), Axis( value.roll, StackRequest.MaxAngle, step ) );
}
