/// <summary>Size grows with text, scale and padding; the pose faces out of the surface, upright.</summary>
public static class SignLayoutTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var design = SignFixture.Design( "abcd" );
		var small = SignLayout.Size( design );
		design.Lines[0].Text = "abcdefgh";
		var wide = SignLayout.Size( design );
		check.True( wide.x > small.x, "longer text is wider" );
		check.Near( small.y, wide.y, 0.001f, "not taller" );
		design.Scale = 2f;
		check.Near( wide.x * 2f, SignLayout.Size( design ).x, 0.001f, "scale" );

		var wall = SignLayout.Pose( Vector3.Zero, Vector3.Forward, -Vector3.Forward );
		check.Near( Vector3.Forward, wall.Rotation.Forward, 0.001f, "faces out of the wall" );
		check.Near( Vector3.Up, wall.Rotation.Up, 0.001f, "upright" );
		check.Near( Vector3.Forward * SignLayout.SurfaceGap, wall.Position, 0.001f, "stands off the surface" );

		var floor = SignLayout.Pose( Vector3.Zero, Vector3.Up, new Vector3( 0, 1, -1 ) );
		check.Near( Vector3.Up, floor.Rotation.Forward, 0.001f, "faces up from a floor" );
		check.Near( new Vector3( 0, 1, 0 ), floor.Rotation.Up, 0.001f, "top of the text is away from the reader" );

		var ceiling = SignLayout.Pose( Vector3.Zero, Vector3.Down, new Vector3( 0, 1, 1 ) );
		check.Near( new Vector3( 0, -1, 0 ), ceiling.Rotation.Up, 0.001f, "ceiling" );
		return check.Result();
	}
}
