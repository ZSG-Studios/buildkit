/// <summary>
/// AlignMath's rotations: shortest arc, turning around a pivot or a line, and aligning lines.
/// </summary>
public static class AlignMathRotateTests
{
	public static string Run()
	{
		var check = new AlignCheck();

		// Shortest arc maps from onto to, for ordinary, identical, opposite and zero input.
		var cases = new[]
		{
			(Vector3.Forward, Vector3.Up),
			(Vector3.Forward, Vector3.Left),
			(new Vector3( 1, 2, 3 ).Normal, new Vector3( -3, 1, 0.5f ).Normal),
			(Vector3.Up, Vector3.Up),
			(Vector3.Up, Vector3.Down),
			(Vector3.Forward, Vector3.Backward)
		};
		foreach ( var (from, to) in cases )
		{
			check.Near( to, AlignMath.ShortestArc( from, to ) * from, 0.001f, $"shortest arc {from} -> {to}" );
		}
		AlignTestAsserts.Same( check, Rotation.Identity, AlignMath.ShortestArc( Vector3.Zero, Vector3.Up ), "zero input gives no rotation" );
		check.Near( 90f, Vector3.GetAngle( Vector3.Up, AlignMath.ShortestArc( Vector3.Forward, Vector3.Left ) * Vector3.Up ), 0.01f, "arc leaves the axis it turns around" );

		// Right-hand rule: +90 around up turns forward to left.
		var start = new Transform( new Vector3( 10, 0, 0 ), Rotation.Identity );
		var turned = AlignMath.RotateAroundLine( start, Vector3.Zero, Vector3.Up, 90f );
		check.Near( new Vector3( 0, 10, 0 ), turned.Position, 0.001f, "position turns around the line" );
		check.Near( Vector3.Left, turned.Rotation.Forward, 0.001f, "facing turns with it" );
		AlignTestAsserts.Same( check, start, AlignMath.RotateAroundLine( turned, Vector3.Zero, Vector3.Up, -90f ), "turning back undoes it" );
		AlignTestAsserts.Same( check, start, AlignMath.RotateAroundLine( start, Vector3.Zero, Vector3.Zero, 45f ), "no axis, no turn" );

		var offAxis = AlignMath.RotateAroundLine( new Transform( new Vector3( 5, 0, 7 ) ), new Vector3( 0, 0, 100 ), Vector3.Up * 3, 180f );
		check.Near( new Vector3( -5, 0, 7 ), offAxis.Position, 0.001f, "height along the axis is kept" );

		var scaled = new Transform( Vector3.Zero, Rotation.Identity, 2f );
		check.Near( 2f, AlignMath.RotateAround( scaled, Vector3.One, Rotation.FromYaw( 30 ) ).Scale.x, 0.0001f, "scale is kept" );

		// Align a line on the prop (pointing forward from its origin) to a world line pointing up from (0,0,50).
		var prop = new Transform( new Vector3( 100, 0, 0 ), Rotation.Identity );
		var aligned = AlignMath.AlignLineToLine( prop, prop.Position, Vector3.Forward, new Vector3( 0, 0, 50 ), Vector3.Up, true );
		check.Near( new Vector3( 0, 0, 50 ), aligned.Position, 0.001f, "line origin moved onto the target line" );
		check.Near( Vector3.Up, aligned.Rotation.Forward, 0.001f, "line direction now along the target" );

		var parallel = AlignMath.AlignLineToLine( prop, prop.Position + Vector3.Left * 10, Vector3.Forward, new Vector3( 0, 0, 50 ), Vector3.Up, false );
		check.Near( Vector3.Up, parallel.Rotation.Forward, 0.001f, "without moving, still turned parallel" );
		check.Near( prop.Position + Vector3.Left * 10, parallel.PointToWorld( Vector3.Left * 10 ), 0.001f, "without moving, the line origin stays put" );

		return check.Result();
	}
}
