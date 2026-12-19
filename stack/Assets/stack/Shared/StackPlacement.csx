/// <summary>
/// The placement math of a stack: where copy n of a prop goes. Pure functions of their inputs, so the
/// ghost preview, the host and the tests all get exactly the same transforms.
/// </summary>
/// <remarks>
/// Copies are laid out by their bounds centre. Each step moves the centre by the prop's size along the
/// stack direction plus <see cref="StackLayout.Offset"/>, both in the layout's frame (the prop's axes or
/// the world's). The rotation turns each copy about its own bounds centre, so a turned copy stays in line.
/// With <see cref="StackLayout.RotatePerItem"/>, copy n is turned n times, and in prop space each step
/// moves half in the previous copy's frame and half in the next one's, so the faces meet on a turn.
/// </remarks>
public static class StackPlacement
{
	/// <summary>
	/// Copies are refused when any of them would land further than this from the world origin on any axis.
	/// </summary>
	public const float WorldLimit = 65536f;

	/// <summary>
	/// The unit axis of a direction, in its frame's coordinates (x forward, y left, z up).
	/// </summary>
	public static Vector3 Axis( StackDirection direction )
	{
		switch ( direction )
		{
			case StackDirection.Down: return Vector3.Down;
			case StackDirection.Front: return Vector3.Forward;
			case StackDirection.Back: return Vector3.Backward;
			case StackDirection.Left: return Vector3.Left;
			case StackDirection.Right: return Vector3.Right;
			default: return Vector3.Up;
		}
	}

	/// <summary>
	/// How far the prop reaches along <paramref name="axis"/> (a unit axis of the frame), given its
	/// local <paramref name="bounds"/>, world <paramref name="rotation"/> and <paramref name="scale"/>.
	/// In prop space that is the bounds size on that axis; in world space it is the size of the
	/// rotated box's world-aligned bounds on that axis.
	/// </summary>
	public static float Extent( StackSpace space, Vector3 axis, Rotation rotation, Vector3 scale, BBox bounds )
	{
		var size = bounds.Size * scale;

		if ( space == StackSpace.Prop )
			return MathF.Abs( axis.x ) * size.x + MathF.Abs( axis.y ) * size.y + MathF.Abs( axis.z ) * size.z;

		return MathF.Abs( Vector3.Dot( axis, rotation.Forward ) ) * size.x
			+ MathF.Abs( Vector3.Dot( axis, rotation.Left ) ) * size.y
			+ MathF.Abs( Vector3.Dot( axis, rotation.Up ) ) * size.z;
	}

	/// <summary>
	/// The step between neighbouring copies' centres, in the layout's frame coordinates.
	/// </summary>
	public static Vector3 Step( StackLayout layout, Transform source, BBox bounds )
	{
		var axis = Axis( layout.Direction );
		return axis * Extent( layout.Space, axis, source.Rotation, source.Scale, bounds ) + layout.Offset;
	}

	/// <summary>
	/// The world transform of copy <paramref name="index"/> (1 is the first copy, 0 the source itself)
	/// of a prop at <paramref name="source"/> with local <paramref name="bounds"/>.
	/// </summary>
	public static Transform Place( StackLayout layout, Transform source, BBox bounds, int index )
	{
		if ( index <= 0 ) return source;

		var all = PlaceAll( layout, source, bounds, index );
		return all[all.Count - 1];
	}

	/// <summary>
	/// The world transforms of copies 1 to <paramref name="count"/>, in order.
	/// </summary>
	public static List<Transform> PlaceAll( StackLayout layout, Transform source, BBox bounds, int count )
	{
		var result = new List<Transform>();
		if ( layout is null || count <= 0 ) return result;

		var step = Step( layout, source, bounds );
		var turn = Rotation.From( layout.Rotation );
		var centreLocal = bounds.Center * source.Scale;
		var centre = source.Position + source.Rotation * centreLocal;
		var frame = layout.Space == StackSpace.Prop ? source.Rotation : Rotation.Identity;

		var rotation = source.Rotation;
		for ( int i = 1; i <= count; i++ )
		{
			Rotation next;
			if ( layout.RotatePerItem )
			{
				next = rotation * turn;
				if ( layout.Space == StackSpace.Prop )
					centre += rotation * (step * 0.5f) + next * (step * 0.5f);
				else
					centre += step;
				rotation = next;
			}
			else
			{
				next = source.Rotation * turn;
				centre = source.Position + source.Rotation * centreLocal + frame * (step * i);
				rotation = next;
			}

			result.Add( new Transform( centre - rotation * centreLocal, rotation, source.Scale ) );
		}

		return result;
	}

	/// <summary>
	/// Whether a placement is a real position inside the world limits.
	/// </summary>
	public static bool InWorld( Transform transform )
	{
		var p = transform.Position;
		if ( !float.IsFinite( p.x ) || !float.IsFinite( p.y ) || !float.IsFinite( p.z ) ) return false;

		return MathF.Abs( p.x ) <= WorldLimit && MathF.Abs( p.y ) <= WorldLimit && MathF.Abs( p.z ) <= WorldLimit;
	}
}
