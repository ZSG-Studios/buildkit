/// <summary>
/// The phrases the construct list shows for construct kinds and pick modes.
/// </summary>
public static class AlignConstructNames
{
	/// <summary>
	/// "#align.kind.*" for a construct kind.
	/// </summary>
	public static string Kind( AlignConstructKind kind ) => kind switch
	{
		AlignConstructKind.Line => "#align.kind.line",
		AlignConstructKind.Plane => "#align.kind.plane",
		_ => "#align.kind.point"
	};

	/// <summary>
	/// "#align.pick.*" for how a construct was picked.
	/// </summary>
	public static string Pick( AlignPickMode mode ) => mode switch
	{
		AlignPickMode.BoundsCenter => "#align.pick.bounds",
		AlignPickMode.Bone => "#align.pick.bone",
		AlignPickMode.Attachment => "#align.pick.attachment",
		AlignPickMode.Midpoint => "#align.pick.midpoint",
		AlignPickMode.LineTwoPoints => "#align.pick.line_points",
		AlignPickMode.LineHitNormal => "#align.pick.line_normal",
		AlignPickMode.PlaneHitNormal => "#align.pick.plane_normal",
		AlignPickMode.PlaneThreePoints => "#align.pick.plane_points",
		_ => "#align.pick.hit"
	};
}
