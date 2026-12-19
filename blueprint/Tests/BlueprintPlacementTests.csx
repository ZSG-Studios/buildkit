/// <summary>
/// Paste placement rests the blueprint's lowest point on the aim point and turns it to the view yaw,
/// and yaw values from clients are wrapped and sanitised.
/// </summary>
public static class BlueprintPlacementTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();

		var bounds = new BBox( new Vector3( -10f, -10f, -25f ), new Vector3( 10f, 10f, 40f ) );
		var placed = BlueprintPlacement.OnSurface( new Vector3( 100f, 200f, 50f ), 90f, bounds );
		check.Near( new Vector3( 100f, 200f, 75f ), placed.Position, 0.001f, "the paste is lifted by the bounds' bottom" );
		check.Near( 90f, placed.Rotation.Angles().yaw, 0.01f, "the paste faces the view yaw" );
		check.Near( 0f, placed.Rotation.Angles().pitch, 0.01f, "the paste is never pitched" );

		var origin = BlueprintPlacement.Origin( new Vector3( 1f, 2f, 3f ), -45f );
		check.Near( new Vector3( 1f, 2f, 3f ), origin.Position, 0.001f, "the origin is the aim point" );
		check.Near( -45f, origin.Rotation.Angles().yaw, 0.01f, "the origin faces the view yaw" );

		check.Near( -90f, BlueprintPlacement.NormalizeYaw( 270f ), 0.001f, "270 wraps to -90" );
		check.Near( 90f, BlueprintPlacement.NormalizeYaw( -270f ), 0.001f, "-270 wraps to 90" );
		check.Near( 10f, BlueprintPlacement.NormalizeYaw( 730f ), 0.001f, "730 wraps to 10" );
		check.Near( 0f, BlueprintPlacement.NormalizeYaw( float.NaN ), 0.001f, "NaN becomes 0" );
		check.Near( 0f, BlueprintPlacement.NormalizeYaw( float.PositiveInfinity ), 0.001f, "infinity becomes 0" );

		return check.Result();
	}
}
