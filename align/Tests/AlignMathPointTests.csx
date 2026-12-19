/// <summary>
/// AlignMath's point helpers: midpoint, average, direction, normalising and plane normals.
/// </summary>
public static class AlignMathPointTests
{
	public static string Run()
	{
		var check = new AlignCheck();

		check.Near( new Vector3( 5, 0, -5 ), AlignMath.Midpoint( new Vector3( 0, 0, 0 ), new Vector3( 10, 0, -10 ) ), 0.0001f, "midpoint" );
		check.Near( new Vector3( 1, 2, 3 ), AlignMath.Average( new List<Vector3> { new( 0, 0, 0 ), new( 2, 4, 6 ), new( 1, 2, 3 ) } ), 0.0001f, "average of three" );
		check.Near( Vector3.Zero, AlignMath.Average( new List<Vector3>() ), 0.0001f, "average of none is zero" );
		check.Near( Vector3.Zero, AlignMath.Average( null ), 0.0001f, "average of null is zero" );

		check.Near( Vector3.Up, AlignMath.Direction( new Vector3( 1, 1, 1 ), new Vector3( 1, 1, 9 ) ), 0.0001f, "direction is unit length" );
		check.Near( Vector3.Zero, AlignMath.Direction( new Vector3( 1, 1, 1 ), new Vector3( 1, 1, 1 ) ), 0.0001f, "same points have no direction" );
		check.Near( Vector3.Zero, AlignMath.Normalize( new Vector3( float.NaN, 0, 0 ) ), 0.0001f, "NaN normalises to zero" );
		check.Near( 1f, AlignMath.Normalize( new Vector3( 3, 4, 0 ) ).Length, 0.0001f, "normalised length" );

		check.Near( Vector3.Up, AlignMath.PlaneNormal( Vector3.Zero, Vector3.Forward, Vector3.Left ), 0.0001f, "x then y makes +z" );
		check.Near( Vector3.Down, AlignMath.PlaneNormal( Vector3.Zero, Vector3.Left, Vector3.Forward ), 0.0001f, "y then x makes -z" );
		check.Near( Vector3.Zero, AlignMath.PlaneNormal( Vector3.Zero, Vector3.Forward, Vector3.Forward * 2 ), 0.0001f, "points on a line have no plane" );

		var perpendicular = AlignMath.AnyPerpendicular( Vector3.Up );
		check.Near( 0f, Vector3.Dot( perpendicular, Vector3.Up ), 0.0001f, "perpendicular to up" );
		check.Near( 1f, perpendicular.Length, 0.0001f, "perpendicular is unit length" );
		check.Near( 0f, Vector3.Dot( AlignMath.AnyPerpendicular( Vector3.Forward ), Vector3.Forward ), 0.0001f, "perpendicular to forward" );

		return check.Result();
	}
}
