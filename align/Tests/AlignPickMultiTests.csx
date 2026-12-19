/// <summary>
/// Multi-click picks: midpoint, two-point lines, three-point planes, the pending clicks in between,
/// degenerate input, and averaging the points in the list.
/// </summary>
public static class AlignPickMultiTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var world = scene.World();
			var set = new AlignConstructSet();

			// Midpoint across two map clicks.
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.Midpoint, world, new Vector3( 0, 0, 0 ), Vector3.Up ), "first midpoint click" );
			check.Equal( 0, set.Count, "nothing made yet" );
			check.Equal( 1, set.Pending.Count, "one click pending" );
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.Midpoint, world, new Vector3( 10, 20, 0 ), Vector3.Up ), "second midpoint click" );
			check.Equal( 1, set.Count, "midpoint made" );
			check.Equal( 0, set.Pending.Count, "pending cleared" );
			check.Near( new Vector3( 5, 10, 0 ), set.Items[0].WorldOrigin(), 0.001f, "halfway" );

			// Line through two points points from the first to the second.
			AlignTestScene.Pick( set, AlignPickMode.LineTwoPoints, world, new Vector3( 0, 0, 0 ), Vector3.Up );
			AlignTestScene.Pick( set, AlignPickMode.LineTwoPoints, world, new Vector3( 0, 0, 30 ), Vector3.Up );
			var line = set.Items[1];
			check.Equal( AlignConstructKind.Line, line.Kind, "a line" );
			check.Near( Vector3.Up, line.WorldDirection(), 0.001f, "first to second" );
			check.Near( Vector3.Zero, line.WorldOrigin(), 0.001f, "starts at the first click" );

			// Plane through three points.
			AlignTestScene.Pick( set, AlignPickMode.PlaneThreePoints, world, new Vector3( 0, 0, 5 ), Vector3.Up );
			AlignTestScene.Pick( set, AlignPickMode.PlaneThreePoints, world, new Vector3( 10, 0, 5 ), Vector3.Up );
			check.Equal( 2, set.Pending.Count, "two of three clicks" );
			AlignTestScene.Pick( set, AlignPickMode.PlaneThreePoints, world, new Vector3( 0, 10, 5 ), Vector3.Up );
			var plane = set.Items[2];
			check.Equal( AlignConstructKind.Plane, plane.Kind, "a plane" );
			check.Near( Vector3.Up, plane.WorldDirection(), 0.001f, "normal by the right-hand rule" );
			check.Near( 5f, plane.WorldOrigin().z, 0.001f, "in the clicked plane" );

			// Degenerate input is refused and starts over.
			AlignTestScene.Pick( set, AlignPickMode.LineTwoPoints, world, new Vector3( 1, 1, 1 ), Vector3.Up );
			check.Equal( "align.refuse.degenerate", AlignTestScene.Pick( set, AlignPickMode.LineTwoPoints, world, new Vector3( 1, 1, 1 ), Vector3.Up ), "same point twice" );
			check.Equal( 0, set.Pending.Count, "pending dropped after a refusal" );
			AlignTestScene.Pick( set, AlignPickMode.PlaneThreePoints, world, new Vector3( 0, 0, 0 ), Vector3.Up );
			AlignTestScene.Pick( set, AlignPickMode.PlaneThreePoints, world, new Vector3( 1, 0, 0 ), Vector3.Up );
			check.Equal( "align.refuse.degenerate", AlignTestScene.Pick( set, AlignPickMode.PlaneThreePoints, world, new Vector3( 2, 0, 0 ), Vector3.Up ), "three points on a line" );

			// Switching mode drops the old clicks.
			AlignTestScene.Pick( set, AlignPickMode.PlaneThreePoints, world, new Vector3( 0, 0, 0 ), Vector3.Up );
			AlignTestScene.Pick( set, AlignPickMode.Midpoint, world, new Vector3( 4, 0, 0 ), Vector3.Up );
			check.Equal( 1, set.Pending.Count, "only the new mode's click" );
			check.Equal( AlignPickMode.Midpoint, set.PendingMode, "new pending mode" );
			set.ClearPending();

			// Clicks all on one box stay anchored to it; clicks across objects are fixed in the world.
			var box = scene.Box( new Vector3( 0, 0, 200 ) );
			var b = box.GetBounds();
			AlignTestScene.Pick( set, AlignPickMode.Midpoint, box, b.Center + Vector3.Up * b.Size.z * 0.5f, Vector3.Up );
			AlignTestScene.Pick( set, AlignPickMode.Midpoint, box, b.Center - Vector3.Up * b.Size.z * 0.5f, Vector3.Down );
			var onBox = set.Items[3];
			check.True( onBox.Anchored && onBox.Anchor == box, "both clicks on the box: anchored" );
			check.Near( b.Center, onBox.WorldOrigin(), 0.01f, "midpoint of top and bottom is the centre" );

			AlignTestScene.Pick( set, AlignPickMode.Midpoint, box, b.Center, Vector3.Up );
			AlignTestScene.Pick( set, AlignPickMode.Midpoint, world, Vector3.Zero, Vector3.Up );
			check.True( !set.Items[4].Anchored, "clicks on two objects: fixed in the world" );

			// Average of every point in the list.
			var avgSet = new AlignConstructSet();
			check.Equal( "align.refuse.need_points", AlignHost.Hooks().Average( Connection.Local, avgSet ), "average needs two points" );
			AlignTestScene.Add( avgSet, AlignConstructKind.Point, new Vector3( 0, 0, 0 ), Vector3.Zero );
			AlignTestScene.Add( avgSet, AlignConstructKind.Line, new Vector3( 100, 100, 100 ), Vector3.Up );
			AlignTestScene.Add( avgSet, AlignConstructKind.Point, new Vector3( 6, 0, 0 ), Vector3.Zero );
			AlignTestScene.Add( avgSet, AlignConstructKind.Point, new Vector3( 0, 9, 0 ), Vector3.Zero );
			check.Equal( null, AlignHost.Hooks().Average( Connection.Local, avgSet ), "average allowed" );
			check.Equal( 5, avgSet.Count, "average point added" );
			check.Near( new Vector3( 2, 3, 0 ), avgSet.Items[4].WorldOrigin(), 0.001f, "average of the points only" );
			check.Equal( "align.refuse.unavailable", AlignHost.Hooks().Average( null, avgSet ), "no caller" );
			check.Equal( "align.refuse.unavailable", AlignHost.Hooks().Average( Connection.Local, null ), "no set" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
