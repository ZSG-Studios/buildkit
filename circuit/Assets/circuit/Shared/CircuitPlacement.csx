/// <summary>
/// Where a Circuit component goes when placed on a surface, shared by the host spawner (which
/// makes it there) and the spawning tools (which draw the placement ghost there), so the two agree.
/// </summary>
public static class CircuitPlacement
{
	/// <summary>
	/// The model every Circuit component's box uses.
	/// </summary>
	public const string ModelPath = "models/dev/box.vmdl";

	/// <summary>
	/// How big the box is, as a fraction of the model.
	/// </summary>
	public const float Scale = 0.2f;

	/// <summary>
	/// The box model, or null when it can't be loaded.
	/// </summary>
	public static Model BoxModel() => Model.Load( ModelPath );

	/// <summary>
	/// Half the placed box's depth: how far its centre sits off the surface.
	/// </summary>
	public static float HalfDepth( Model model ) => (model?.Bounds.Size.x ?? 50) * Scale * 0.5f;

	/// <summary>
	/// Half a look's depth: how far a part of that look sits off the surface
	/// (see <see cref="CircuitLooks"/>, whose entries place with this).
	/// </summary>
	public static float HalfDepth( float depth ) => depth * 0.5f;

	/// <summary>
	/// The placed box's transform for a surface point whose rotation's forward points out of the
	/// surface: resting on the surface, facing out of it, scaled down.
	/// </summary>
	public static Transform Place( Transform surface, Model model )
	{
		return new Transform( surface.Position + surface.Rotation.Forward * HalfDepth( model ), surface.Rotation, Scale );
	}

	/// <summary>
	/// Whether every axis of <paramref name="v"/> is a real number.
	/// </summary>
	public static bool IsFinite( Vector3 v ) => float.IsFinite( v.x ) && float.IsFinite( v.y ) && float.IsFinite( v.z );

	/// <summary>
	/// Whether every part of <paramref name="r"/> is a real number.
	/// </summary>
	public static bool IsFinite( Rotation r ) => float.IsFinite( r.x ) && float.IsFinite( r.y ) && float.IsFinite( r.z ) && float.IsFinite( r.w );
}
