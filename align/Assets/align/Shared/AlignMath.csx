/// <summary>
/// The transform math behind every Align action. Pure functions with no scene access, so the host
/// and the tests get exactly the same answers. Rotations are applied in world space around a pivot,
/// and the scale of a transform is always kept.
/// </summary>
public static class AlignMath
{
	/// <summary>
	/// Lengths and dot-product slack below this count as zero.
	/// </summary>
	public const float Epsilon = 0.0001f;

	/// <summary>
	/// The point halfway between <paramref name="a"/> and <paramref name="b"/>.
	/// </summary>
	public static Vector3 Midpoint( Vector3 a, Vector3 b ) => (a + b) * 0.5f;

	/// <summary>
	/// The average of <paramref name="points"/>, or zero for an empty list.
	/// </summary>
	public static Vector3 Average( IReadOnlyList<Vector3> points )
	{
		if ( points is null || points.Count == 0 ) return Vector3.Zero;

		var sum = Vector3.Zero;
		foreach ( var point in points ) sum += point;
		return sum / points.Count;
	}

	/// <summary>
	/// The unit direction from <paramref name="from"/> to <paramref name="to"/>, or zero when the points
	/// are (almost) the same.
	/// </summary>
	public static Vector3 Direction( Vector3 from, Vector3 to ) => Normalize( to - from );

	/// <summary>
	/// <paramref name="v"/> scaled to length one, or zero when it is too short to have a direction.
	/// </summary>
	public static Vector3 Normalize( Vector3 v )
	{
		var length = v.Length;
		return length < Epsilon || !float.IsFinite( length ) ? Vector3.Zero : v / length;
	}

	/// <summary>
	/// The unit normal of the plane through three points (right-handed: a→b, then a→c), or zero when
	/// the points are on one line.
	/// </summary>
	public static Vector3 PlaneNormal( Vector3 a, Vector3 b, Vector3 c ) => Normalize( Vector3.Cross( b - a, c - a ) );

	/// <summary>
	/// The smallest rotation that turns direction <paramref name="from"/> onto direction
	/// <paramref name="to"/>. Opposite directions turn half a circle around an axis perpendicular to
	/// both. Zero-length input gives no rotation.
	/// </summary>
	public static Rotation ShortestArc( Vector3 from, Vector3 to )
	{
		from = Normalize( from );
		to = Normalize( to );
		if ( from.IsNearlyZero() || to.IsNearlyZero() ) return Rotation.Identity;

		var dot = Math.Clamp( Vector3.Dot( from, to ), -1f, 1f );
		if ( dot > 1f - Epsilon ) return Rotation.Identity;
		if ( dot < -1f + Epsilon ) return Rotation.FromAxis( AnyPerpendicular( from ), 180f );

		var axis = Normalize( Vector3.Cross( from, to ) );
		return Rotation.FromAxis( axis, MathF.Acos( dot ) * 180f / MathF.PI );
	}

	/// <summary>
	/// Some unit vector perpendicular to <paramref name="v"/>.
	/// </summary>
	public static Vector3 AnyPerpendicular( Vector3 v )
	{
		var helper = MathF.Abs( v.z ) < 0.9f ? Vector3.Up : Vector3.Forward;
		return Normalize( Vector3.Cross( v, helper ) );
	}

	/// <summary>
	/// <paramref name="t"/> moved by <paramref name="delta"/>.
	/// </summary>
	public static Transform Translate( Transform t, Vector3 delta ) => t.WithPosition( t.Position + delta );

	/// <summary>
	/// <paramref name="t"/> moved so that <paramref name="from"/> (a point on it) lands on <paramref name="to"/>.
	/// </summary>
	public static Transform MovePointToPoint( Transform t, Vector3 from, Vector3 to ) => Translate( t, to - from );

	/// <summary>
	/// <paramref name="t"/> turned by <paramref name="rotation"/> (in world space) around <paramref name="pivot"/>.
	/// </summary>
	public static Transform RotateAround( Transform t, Vector3 pivot, Rotation rotation )
	{
		var position = pivot + rotation * (t.Position - pivot);
		return new Transform( position, rotation * t.Rotation, t.Scale );
	}

	/// <summary>
	/// <paramref name="t"/> turned <paramref name="degrees"/> around the line through <paramref name="origin"/>
	/// along <paramref name="axis"/>. Positive angles turn counter-clockwise looking down the axis.
	/// </summary>
	public static Transform RotateAroundLine( Transform t, Vector3 origin, Vector3 axis, float degrees )
	{
		axis = Normalize( axis );
		if ( axis.IsNearlyZero() ) return t;

		return RotateAround( t, origin, Rotation.FromAxis( axis, degrees ) );
	}

	/// <summary>
	/// <paramref name="t"/> turned around <paramref name="fromOrigin"/> so the line along
	/// <paramref name="fromDirection"/> points along <paramref name="toDirection"/>. With
	/// <paramref name="moveOnto"/> it is then moved so <paramref name="fromOrigin"/> lands on
	/// <paramref name="toOrigin"/>, putting the two lines on top of each other.
	/// </summary>
	public static Transform AlignLineToLine( Transform t, Vector3 fromOrigin, Vector3 fromDirection, Vector3 toOrigin, Vector3 toDirection, bool moveOnto )
	{
		var turned = RotateAround( t, fromOrigin, ShortestArc( fromDirection, toDirection ) );
		return moveOnto ? MovePointToPoint( turned, fromOrigin, toOrigin ) : turned;
	}

	/// <summary>
	/// <paramref name="point"/> reflected across the plane through <paramref name="planeOrigin"/> with
	/// normal <paramref name="normal"/>.
	/// </summary>
	public static Vector3 ReflectPoint( Vector3 point, Vector3 planeOrigin, Vector3 normal )
	{
		normal = Normalize( normal );
		return point - 2f * Vector3.Dot( point - planeOrigin, normal ) * normal;
	}

	/// <summary>
	/// Direction <paramref name="v"/> reflected across a plane with normal <paramref name="normal"/>.
	/// </summary>
	public static Vector3 ReflectVector( Vector3 v, Vector3 normal )
	{
		normal = Normalize( normal );
		return v - 2f * Vector3.Dot( v, normal ) * normal;
	}

	/// <summary>
	/// <paramref name="t"/> mirrored across a plane. A real mirror image would turn the prop inside out,
	/// so the forward and up axes are reflected and the left axis follows from them: a prop that is
	/// symmetric left to right looks exactly like its reflection. Mirroring twice gives back the start.
	/// </summary>
	public static Transform Mirror( Transform t, Vector3 planeOrigin, Vector3 normal )
	{
		normal = Normalize( normal );
		if ( normal.IsNearlyZero() ) return t;

		var forward = ReflectVector( t.Rotation.Forward, normal );
		var up = ReflectVector( t.Rotation.Up, normal );
		var position = ReflectPoint( t.Position, planeOrigin, normal );
		return new Transform( position, Rotation.LookAt( forward, up ), t.Scale );
	}

	/// <summary>
	/// <paramref name="value"/> rounded to the nearest multiple of <paramref name="step"/>. A step of zero
	/// or less leaves it alone.
	/// </summary>
	public static float Snap( float value, float step ) => step <= 0f ? value : MathF.Round( value / step ) * step;

	/// <summary>
	/// Each axis of <paramref name="v"/> rounded to the nearest multiple of <paramref name="grid"/>.
	/// </summary>
	public static Vector3 Snap( Vector3 v, float grid ) => new( Snap( v.x, grid ), Snap( v.y, grid ), Snap( v.z, grid ) );

	/// <summary>
	/// Pitch, yaw and roll each rounded to the nearest multiple of <paramref name="step"/> degrees.
	/// </summary>
	public static Angles Snap( Angles angles, float step ) => new( Snap( angles.pitch, step ), Snap( angles.yaw, step ), Snap( angles.roll, step ) );

	/// <summary>
	/// <paramref name="t"/> with its position on the <paramref name="grid"/> and, when
	/// <paramref name="angleStep"/> is above zero, its angles on multiples of that step.
	/// </summary>
	public static Transform SnapToGrid( Transform t, float grid, float angleStep )
	{
		var rotation = angleStep > 0f ? Rotation.From( Snap( t.Rotation.Angles(), angleStep ) ) : t.Rotation;
		return new Transform( Snap( t.Position, grid ), rotation, t.Scale );
	}

	/// <summary>
	/// <paramref name="t"/> moved by <paramref name="offset"/> and turned by <paramref name="angles"/>.
	/// In local space both follow the prop's own axes (moved first, then turned in place); in world
	/// space the offset is along the world axes and the turn is around them, about the prop's position.
	/// </summary>
	public static Transform Offset( Transform t, Vector3 offset, Angles angles, AlignSpace space )
	{
		var turn = Rotation.From( angles );
		if ( space == AlignSpace.Local )
			return new Transform( t.Position + t.Rotation * offset, t.Rotation * turn, t.Scale );

		return new Transform( t.Position + offset, turn * t.Rotation, t.Scale );
	}

	/// <summary>
	/// The unit axis for a nudge direction, in the frame of <paramref name="rotation"/>.
	/// Pass <see cref="Rotation.Identity"/> for world axes.
	/// </summary>
	public static Vector3 Axis( AlignNudgeDirection direction, Rotation rotation )
	{
		var local = direction switch
		{
			AlignNudgeDirection.Forward => Vector3.Forward,
			AlignNudgeDirection.Back => Vector3.Backward,
			AlignNudgeDirection.Left => Vector3.Left,
			AlignNudgeDirection.Right => Vector3.Right,
			AlignNudgeDirection.Up => Vector3.Up,
			_ => Vector3.Down
		};

		return rotation * local;
	}

	/// <summary>
	/// <paramref name="t"/> moved <paramref name="step"/> units along a nudge direction.
	/// </summary>
	public static Transform NudgeMove( Transform t, AlignNudgeDirection direction, float step, AlignSpace space )
	{
		var frame = space == AlignSpace.Local ? t.Rotation : Rotation.Identity;
		return Translate( t, Axis( direction, frame ) * step );
	}

	/// <summary>
	/// <paramref name="t"/> turned <paramref name="degrees"/> around a nudge direction through its own position.
	/// </summary>
	public static Transform NudgeRotate( Transform t, AlignNudgeDirection direction, float degrees, AlignSpace space )
	{
		var frame = space == AlignSpace.Local ? t.Rotation : Rotation.Identity;
		return RotateAroundLine( t, t.Position, Axis( direction, frame ), degrees );
	}

	/// <summary>
	/// Whether every number in <paramref name="t"/> is finite (no NaN or infinity).
	/// </summary>
	public static bool IsFinite( Transform t )
	{
		var p = t.Position;
		var r = t.Rotation;
		return float.IsFinite( p.x ) && float.IsFinite( p.y ) && float.IsFinite( p.z )
			&& float.IsFinite( r.x ) && float.IsFinite( r.y ) && float.IsFinite( r.z ) && float.IsFinite( r.w );
	}
}
