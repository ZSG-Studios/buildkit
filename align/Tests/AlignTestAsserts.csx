/// <summary>
/// Test helper: rotation checks for <see cref="AlignCheck"/>, comparing a rotation by its forward
/// and up axes (so equal rotations with opposite quaternion signs still match).
/// </summary>
public static class AlignTestAsserts
{
	/// <summary>
	/// Records a failure unless the two rotations point the same way.
	/// </summary>
	public static void Same( AlignCheck check, Rotation expected, Rotation actual, string what )
	{
		check.Near( expected.Forward, actual.Forward, 0.001f, what + " (forward)" );
		check.Near( expected.Up, actual.Up, 0.001f, what + " (up)" );
	}

	/// <summary>
	/// Records a failure unless the two transforms have the same position and rotation.
	/// </summary>
	public static void Same( AlignCheck check, Transform expected, Transform actual, string what )
	{
		check.Near( expected.Position, actual.Position, 0.01f, what + " (position)" );
		Same( check, expected.Rotation, actual.Rotation, what );
	}
}
