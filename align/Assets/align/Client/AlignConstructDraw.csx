/// <summary>
/// Draws a player's constructs in the world with the scene's debug overlay, each frame the Align
/// tool is out. Scripts can't use Painter, so this is how the constructs are shown. Points are small
/// crosses, lines are arrows, planes are squares with their normal. The constructs the current action
/// uses are drawn in the accent colour.
/// </summary>
public static class AlignConstructDraw
{
	const float PointSize = 3f;
	const float LineLength = 32f;
	const float PlaneSize = 16f;
	const float ArrowSize = 4f;

	/// <summary>
	/// Draws every live construct and pending click in <paramref name="set"/> for this frame.
	/// </summary>
	public static void Draw( Scene scene, AlignConstructSet set, int sourceIndex, int targetIndex )
	{
		if ( scene is null || set is null ) return;

		var items = set.Items;
		for ( int i = 0; i < items.Count; i++ )
		{
			var item = items[i];
			if ( !item.IsLive ) continue;

			var used = i == sourceIndex || i == targetIndex;
			var color = used ? AlignLook.Accent : AlignLook.Valid.WithAlpha( 0.7f );
			DrawOne( scene, item, color );
		}

		foreach ( var click in set.Pending )
		{
			if ( click.IsLive ) DrawOne( scene, click, AlignLook.Accent.WithAlpha( 0.6f ) );
		}
	}

	static void DrawOne( Scene scene, AlignConstruct construct, Color color )
	{
		var origin = construct.WorldOrigin();
		var direction = construct.WorldDirection();

		switch ( construct.Kind )
		{
			case AlignConstructKind.Point:
				Line( scene, origin - Vector3.Forward * PointSize, origin + Vector3.Forward * PointSize, color );
				Line( scene, origin - Vector3.Left * PointSize, origin + Vector3.Left * PointSize, color );
				Line( scene, origin - Vector3.Up * PointSize, origin + Vector3.Up * PointSize, color );
				break;

			case AlignConstructKind.Line:
				Arrow( scene, origin - direction * LineLength * 0.25f, origin + direction * LineLength, color );
				break;

			default:
				var side = AlignMath.AnyPerpendicular( direction ) * PlaneSize;
				var other = Vector3.Cross( direction, side.Normal ) * PlaneSize;
				var a = origin + side + other;
				var b = origin - side + other;
				var c = origin - side - other;
				var d = origin + side - other;
				Line( scene, a, b, color );
				Line( scene, b, c, color );
				Line( scene, c, d, color );
				Line( scene, d, a, color );
				Arrow( scene, origin, origin + direction * PlaneSize, color );
				break;
		}
	}

	static void Arrow( Scene scene, Vector3 from, Vector3 to, Color color )
	{
		Line( scene, from, to, color );

		var direction = AlignMath.Direction( from, to );
		if ( direction.IsNearlyZero() ) return;

		var side = AlignMath.AnyPerpendicular( direction ) * ArrowSize;
		var back = to - direction * ArrowSize * 1.5f;
		Line( scene, to, back + side, color );
		Line( scene, to, back - side, color );
	}

	static void Line( Scene scene, Vector3 from, Vector3 to, Color color )
	{
		scene.DebugOverlay.Line( from, to, color, 0f, default, true );
	}
}
