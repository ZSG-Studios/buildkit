/// <summary>
/// Constructs store anchored values in the anchor's space, follow the anchor, and go stale with it.
/// </summary>
public static class AlignConstructTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var box = scene.Box( new Vector3( 100, 0, 0 ), Rotation.FromYaw( 90 ) );
			var line = AlignConstruct.Create( AlignConstructKind.Line, AlignPickMode.LineHitNormal, box, new Vector3( 100, 10, 0 ), Vector3.Up * 4 );

			check.True( line.Anchored, "made on an object, so anchored" );
			check.Equal( box, line.Anchor, "anchor" );
			check.Near( new Vector3( 10, 0, 0 ), line.LocalOrigin, 0.001f, "origin in the box's local space" );
			check.Near( new Vector3( 100, 10, 0 ), line.WorldOrigin(), 0.001f, "world origin as picked" );
			check.Near( Vector3.Up, line.WorldDirection(), 0.001f, "direction normalised" );

			box.WorldTransform = new Transform( new Vector3( 0, 0, 50 ), Rotation.FromPitch( 90 ) );
			check.Near( box.WorldTransform.PointToWorld( new Vector3( 10, 0, 0 ) ), line.WorldOrigin(), 0.001f, "origin follows the box" );
			check.Near( box.WorldRotation * Vector3.Up, line.WorldDirection(), 0.001f, "direction turns with the box" );
			check.True( line.IsLive, "live while the box exists" );

			box.DestroyImmediate();
			check.True( !line.IsLive, "stale once the box is gone" );

			var fixedPoint = AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, new Vector3( 1, 2, 3 ), Vector3.Zero );
			check.True( !fixedPoint.Anchored, "no object, so fixed in the world" );
			check.True( fixedPoint.IsLive, "world constructs are always live" );
			check.Near( new Vector3( 1, 2, 3 ), fixedPoint.WorldOrigin(), 0.0001f, "world origin" );
			check.Near( Vector3.Zero, fixedPoint.WorldDirection(), 0.0001f, "points have no direction" );
			check.Equal( AlignPickMode.HitPosition, fixedPoint.Source, "source kept" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
