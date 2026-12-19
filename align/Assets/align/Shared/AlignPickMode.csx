/// <summary>
/// How secondary fire turns what the player aims at into a construct. Some modes take more than one
/// click (midpoint and two-point lines take two, three-point planes take three).
/// </summary>
public enum AlignPickMode
{
	[Title( "#align.pick.hit" )] HitPosition,
	[Title( "#align.pick.bounds" )] BoundsCenter,
	[Title( "#align.pick.bone" )] Bone,
	[Title( "#align.pick.attachment" )] Attachment,
	[Title( "#align.pick.midpoint" )] Midpoint,
	[Title( "#align.pick.line_points" )] LineTwoPoints,
	[Title( "#align.pick.line_normal" )] LineHitNormal,
	[Title( "#align.pick.plane_normal" )] PlaneHitNormal,
	[Title( "#align.pick.plane_points" )] PlaneThreePoints
}
