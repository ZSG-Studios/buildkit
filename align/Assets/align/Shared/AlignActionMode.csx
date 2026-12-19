/// <summary>
/// What primary fire does to the prop under the crosshair.
/// </summary>
public enum AlignActionMode
{
	/// <summary>Moves the prop so the source point lands on the target point.</summary>
	[Title( "#align.action.move" )] MoveToPoint,

	/// <summary>Turns the prop so the source line points along the target line.</summary>
	[Title( "#align.action.align" )] AlignLines,

	/// <summary>Turns the prop around the source line by the rotate angle.</summary>
	[Title( "#align.action.rotate" )] RotateAroundLine,

	/// <summary>Mirrors the prop across the source plane.</summary>
	[Title( "#align.action.mirror" )] Mirror,

	/// <summary>Snaps the prop's position (and optionally its angles) to the grid.</summary>
	[Title( "#align.action.snap" )] SnapToGrid,

	/// <summary>Moves and turns the prop by the offset settings.</summary>
	[Title( "#align.action.offset" )] Offset,

	/// <summary>Moves the prop one nudge step along the nudge direction.</summary>
	[Title( "#align.action.nudge_move" )] NudgeMove,

	/// <summary>Turns the prop one nudge angle around the nudge direction.</summary>
	[Title( "#align.action.nudge_rotate" )] NudgeRotate
}
