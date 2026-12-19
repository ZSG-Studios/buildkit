/// <summary>
/// Single-click picks on the host: hit position, bounding-box centre, hit-normal lines and planes,
/// and picks on the map.
/// </summary>
public static class AlignPickTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var box = scene.Box( new Vector3( 200, 0, 100 ), Rotation.FromYaw( 45 ) );
			var bounds = box.GetBounds();
			var top = bounds.Center + Vector3.Up * bounds.Size.z * 0.5f;
			var set = new AlignConstructSet();

			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.HitPosition, box, top, Vector3.Up ), "hit position allowed" );
			check.Equal( 1, set.Count, "one construct" );
			var point = set.Items[0];
			check.Equal( AlignConstructKind.Point, point.Kind, "a point" );
			check.True( point.Anchored && point.Anchor == box, "anchored to the clicked box" );
			check.Near( top, point.WorldOrigin(), 0.01f, "at the hit" );

			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.BoundsCenter, box, top, Vector3.Up ), "bounds centre allowed" );
			var centre = set.Items[1];
			check.Near( box.WorldTransform.PointToWorld( box.GetLocalBounds().Center ), centre.WorldOrigin(), 0.01f, "at the box's centre" );
			check.Equal( AlignPickMode.BoundsCenter, centre.Source, "source recorded" );

			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.LineHitNormal, box, top, Vector3.Up ), "hit-normal line allowed" );
			var line = set.Items[2];
			check.Equal( AlignConstructKind.Line, line.Kind, "a line" );
			check.Near( Vector3.Up, line.WorldDirection(), 0.001f, "along the surface normal" );
			check.Near( top, line.WorldOrigin(), 0.01f, "from the hit" );

			var side = bounds.Center + Vector3.Left * bounds.Size.y * 0.4f;
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.PlaneHitNormal, box, side, Vector3.Left ), "hit-normal plane allowed" );
			var plane = set.Items[3];
			check.Equal( AlignConstructKind.Plane, plane.Kind, "a plane" );
			check.Near( Vector3.Left, plane.WorldDirection(), 0.001f, "normal along the surface normal" );

			// The map can be picked; the construct is fixed in the world.
			var world = scene.World();
			var floor = new Vector3( 500, 500, 0 );
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.HitPosition, world, floor, Vector3.Up ), "a point on the map" );
			check.True( !set.Items[4].Anchored, "map points are fixed in the world" );
			check.Near( floor, set.Items[4].WorldOrigin(), 0.01f, "map point position" );
			check.Equal( "align.refuse.no_bounds", AlignTestScene.Pick( set, AlignPickMode.BoundsCenter, world, floor, Vector3.Up ), "the map has no centre" );

			// Constructs on the box follow it.
			box.WorldPosition += Vector3.Up * 10;
			check.Near( top + Vector3.Up * 10, point.WorldOrigin(), 0.01f, "the picked point moves with the box" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
