/// <summary>
/// Draws a player's constructs in the world with the scene's debug overlay, each frame the Align
/// tool is out. Scripts can't use Painter, so this is how the constructs are shown. Points are small
/// crosses, lines are arrows, planes are squares with their normal. The constructs the current action
/// uses are drawn in the accent colour. <see cref="Segments"/> works out the lines and
/// <see cref="Draw"/> draws them.
/// </summary>
public static class AlignConstructDraw
{
	/// <summary>
	/// Half the width of a point's cross, in units.
	/// </summary>
	public const float PointSize = 3f;

	/// <summary>
	/// How far a line's arrow reaches past its origin, in units.
	/// </summary>
	public const float LineLength = 32f;

	/// <summary>
	/// Half the width of a plane's square, and the length of its normal arrow, in units.
	/// </summary>
	public const float PlaneSize = 16f;

	const float ArrowSize = 4f;

	/// <summary>
	/// Draws every live construct and pending click in <paramref name="set"/> for this frame.
	/// </summary>
	public static void Draw( Scene scene, AlignConstructSet set, int sourceIndex, int targetIndex )
	{
		if ( scene is null ) return;

		foreach ( var segment in Segments( set, sourceIndex, targetIndex ) )
		{
			scene.DebugOverlay.Line( segment.From, segment.To, segment.Color, 0f, default, true );
		}
	}

	/// <summary>
	/// The lines that draw every live construct of <paramref name="set"/> (the ones at
	/// <paramref name="sourceIndex"/> and <paramref name="targetIndex"/> in the accent colour, the
	/// rest faded white) and then its pending clicks (faded accent). Gone constructs draw nothing.
	/// </summary>
	public static List<AlignDrawSegment> Segments( AlignConstructSet set, int sourceIndex, int targetIndex )
	{
		var segments = new List<AlignDrawSegment>();
		if ( set is null ) return segments;

		var items = set.Items;
		for ( int i = 0; i < items.Count; i++ )
		{
			var item = items[i];
			if ( !item.IsLive ) continue;

			var used = i == sourceIndex || i == targetIndex;
			AddOne( segments, item, used ? AlignLook.Accent : AlignLook.Valid.WithAlpha( 0.7f ) );
		}

		foreach ( var click in set.Pending )
		{
			if ( click.IsLive ) AddOne( segments, click, AlignLook.Accent.WithAlpha( 0.6f ) );
		}

		return segments;
	}

	static void AddOne( List<AlignDrawSegment> segments, AlignConstruct construct, Color color )
	{
		var origin = construct.WorldOrigin();
		var direction = construct.WorldDirection();

		switch ( construct.Kind )
		{
			case AlignConstructKind.Point:
				Line( segments, origin - Vector3.Forward * PointSize, origin + Vector3.Forward * PointSize, color );
				Line( segments, origin - Vector3.Left * PointSize, origin + Vector3.Left * PointSize, color );
				Line( segments, origin - Vector3.Up * PointSize, origin + Vector3.Up * PointSize, color );
				break;

			case AlignConstructKind.Line:
				Arrow( segments, origin - direction * LineLength * 0.25f, origin + direction * LineLength, color );
				break;

			default:
				var side = AlignMath.AnyPerpendicular( direction ) * PlaneSize;
				var other = Vector3.Cross( direction, side.Normal ) * PlaneSize;
				var a = origin + side + other;
				var b = origin - side + other;
				var c = origin - side - other;
				var d = origin + side - other;
				Line( segments, a, b, color );
				Line( segments, b, c, color );
				Line( segments, c, d, color );
				Line( segments, d, a, color );
				Arrow( segments, origin, origin + direction * PlaneSize, color );
				break;
		}
	}

	static void Arrow( List<AlignDrawSegment> segments, Vector3 from, Vector3 to, Color color )
	{
		Line( segments, from, to, color );

		var direction = AlignMath.Direction( from, to );
		if ( direction.IsNearlyZero() ) return;

		var side = AlignMath.AnyPerpendicular( direction ) * ArrowSize;
		var back = to - direction * ArrowSize * 1.5f;
		Line( segments, to, back + side, color );
		Line( segments, to, back - side, color );
	}

	static void Line( List<AlignDrawSegment> segments, Vector3 from, Vector3 to, Color color )
	{
		segments.Add( new AlignDrawSegment { From = from, To = to, Color = color } );
	}
}
