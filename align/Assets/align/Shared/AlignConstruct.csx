/// <summary>
/// One point, line or plane a player has picked. A construct picked on an object is stored in that
/// object's local space, so it follows the object when it moves. One picked on the world (or across
/// two objects) is stored in world space.
/// </summary>
public sealed class AlignConstruct
{
	/// <summary>
	/// Point, line or plane.
	/// </summary>
	public AlignConstructKind Kind { get; set; }

	/// <summary>
	/// How it was picked, shown in the construct list.
	/// </summary>
	public AlignPickMode Source { get; set; }

	/// <summary>
	/// Whether <see cref="LocalOrigin"/> and <see cref="LocalDirection"/> are relative to <see cref="Anchor"/>.
	/// </summary>
	public bool Anchored { get; set; }

	/// <summary>
	/// The object the construct is attached to, when <see cref="Anchored"/>.
	/// </summary>
	public GameObject Anchor { get; set; }

	/// <summary>
	/// The construct's position, in the anchor's local space (or world space when not anchored).
	/// </summary>
	public Vector3 LocalOrigin { get; set; }

	/// <summary>
	/// The line's direction or the plane's normal (unit length), in the anchor's local space (or world
	/// space when not anchored). Zero for points.
	/// </summary>
	public Vector3 LocalDirection { get; set; }

	/// <summary>
	/// False once the object it was attached to has been removed.
	/// </summary>
	public bool IsLive => !Anchored || Anchor.IsValid();

	/// <summary>
	/// The construct's position in the world right now.
	/// </summary>
	public Vector3 WorldOrigin() => Anchored && Anchor.IsValid() ? Anchor.WorldTransform.PointToWorld( LocalOrigin ) : LocalOrigin;

	/// <summary>
	/// The construct's direction (line) or normal (plane) in the world right now, unit length.
	/// </summary>
	public Vector3 WorldDirection()
	{
		var direction = Anchored && Anchor.IsValid() ? Anchor.WorldRotation * LocalDirection : LocalDirection;
		return AlignMath.Normalize( direction );
	}

	/// <summary>
	/// Makes a construct from world-space values, attached to <paramref name="anchor"/> when it is a
	/// valid object, otherwise fixed in the world.
	/// </summary>
	public static AlignConstruct Create( AlignConstructKind kind, AlignPickMode source, GameObject anchor, Vector3 worldOrigin, Vector3 worldDirection )
	{
		var construct = new AlignConstruct { Kind = kind, Source = source };
		var direction = AlignMath.Normalize( worldDirection );

		if ( anchor.IsValid() )
		{
			construct.Anchored = true;
			construct.Anchor = anchor;
			construct.LocalOrigin = anchor.WorldTransform.PointToLocal( worldOrigin );
			construct.LocalDirection = anchor.WorldRotation.Inverse * direction;
		}
		else
		{
			construct.LocalOrigin = worldOrigin;
			construct.LocalDirection = direction;
		}

		return construct;
	}
}
