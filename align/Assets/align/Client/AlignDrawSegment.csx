/// <summary>
/// One straight line of the construct drawing: where it runs and its colour.
/// </summary>
public sealed class AlignDrawSegment
{
	/// <summary>
	/// Where the line starts, in the world.
	/// </summary>
	public Vector3 From { get; set; }

	/// <summary>
	/// Where the line ends, in the world.
	/// </summary>
	public Vector3 To { get; set; }

	/// <summary>
	/// The line's colour.
	/// </summary>
	public Color Color { get; set; }
}
