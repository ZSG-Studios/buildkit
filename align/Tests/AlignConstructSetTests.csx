/// <summary>
/// The construct set: adding, removing, pruning, pending clicks and resolving slots for actions.
/// </summary>
public static class AlignConstructSetTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var set = new AlignConstructSet();
			var version = set.Version;

			var p1 = AlignTestScene.Add( set, AlignConstructKind.Point, new Vector3( 1, 0, 0 ), Vector3.Zero );
			var l1 = AlignTestScene.Add( set, AlignConstructKind.Line, Vector3.Zero, Vector3.Up );
			var p2 = AlignTestScene.Add( set, AlignConstructKind.Point, new Vector3( 2, 0, 0 ), Vector3.Zero );
			var pl = AlignTestScene.Add( set, AlignConstructKind.Plane, Vector3.Zero, Vector3.Up );
			check.Equal( 4, set.Count, "four added" );
			check.True( set.Version > version, "version goes up" );
			set.Add( null );
			check.Equal( 4, set.Count, "null isn't added" );

			// Automatic slots: first of the kind, then the next one after it.
			check.Equal( p1, set.Resolve( AlignConstructKind.Point, 0 ), "auto source point" );
			check.Equal( p2, set.Resolve( AlignConstructKind.Point, 0, p1 ), "auto target point skips the source" );
			check.Equal( l1, set.Resolve( AlignConstructKind.Line, 0 ), "auto line" );
			check.Equal( null, set.Resolve( AlignConstructKind.Line, 0, l1 ), "no second line" );
			check.Equal( pl, set.Resolve( AlignConstructKind.Plane, 0 ), "auto plane" );

			// Exact slots are 1-based and must be the right kind.
			check.Equal( p2, set.Resolve( AlignConstructKind.Point, 3 ), "slot 3 is the second point" );
			check.Equal( null, set.Resolve( AlignConstructKind.Point, 2 ), "slot 2 is a line, not a point" );
			check.Equal( null, set.Resolve( AlignConstructKind.Point, 9 ), "slot past the end" );
			check.Equal( null, set.Resolve( AlignConstructKind.Point, 1, p1 ), "a slot equal to the excluded one" );
			check.Equal( p1, set.Resolve( AlignConstructKind.Point, 1, p2 ), "explicit target before the source" );
			check.Equal( 2, set.ResolveIndex( AlignConstructKind.Point, 0, 0 ), "index form" );

			check.Equal( 2, set.PointPositions().Count, "two point positions" );

			check.True( set.RemoveAt( 1 ), "remove the line" );
			check.True( !set.RemoveAt( 7 ), "out of range does nothing" );
			check.True( !set.RemoveAt( -1 ), "negative does nothing" );
			check.Equal( 3, set.Count, "three left" );
			check.Equal( null, set.Resolve( AlignConstructKind.Line, 0 ), "line gone" );

			// Pruning drops constructs on removed objects.
			var box = scene.Box( Vector3.Zero );
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, box, Vector3.Zero, Vector3.Zero ) );
			set.AddPending( AlignPickMode.Midpoint, AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.Midpoint, box, Vector3.Zero, Vector3.Zero ) );
			box.DestroyImmediate();
			check.Equal( -1, set.ResolveIndex( AlignConstructKind.Point, 4 ), "a stale construct can't be used" );
			check.Equal( 2, set.Prune(), "one construct and one pending click pruned" );
			check.Equal( 3, set.Count, "back to three" );
			check.Equal( 0, set.Pending.Count, "pending pruned" );

			// Pending clicks belong to one mode.
			check.Equal( 1, set.AddPending( AlignPickMode.LineTwoPoints, p1 ), "first click" );
			check.Equal( 2, set.AddPending( AlignPickMode.LineTwoPoints, p2 ), "second click" );
			check.Equal( 1, set.AddPending( AlignPickMode.PlaneThreePoints, p1 ), "another mode starts over" );
			check.Equal( AlignPickMode.PlaneThreePoints, set.PendingMode, "pending mode" );
			set.ClearPending();
			check.Equal( 0, set.Pending.Count, "pending cleared" );

			set.Clear();
			check.Equal( 0, set.Count, "cleared" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
