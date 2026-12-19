/// <summary>
/// The three kinds of construct Align works with. Points are positions, lines are a position and a
/// direction, and planes are a position and a normal.
/// </summary>
public enum AlignConstructKind
{
	[Title( "#align.kind.point" )] Point,
	[Title( "#align.kind.line" )] Line,
	[Title( "#align.kind.plane" )] Plane
}
