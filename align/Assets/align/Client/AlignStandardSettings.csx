/// <summary>
/// The ordinary settings shown alongside the axis editor. Forward directly to the
/// supplied tool so live settings and isolated preset drafts each keep their own values.
/// </summary>
public sealed class AlignStandardSettings
{
	readonly AlignTool tool;

	public AlignStandardSettings( AlignTool target )
	{
		tool = target;
	}

	[Property, Group( "#align.group.pick" ), Title( "#align.setting.pick" ), Description( "#align.tip.pick" ), Order( 0 )]
	public AlignPickMode PickMode
	{
		get { return tool.PickMode; }
		set { tool.PickMode = value; }
	}

	[Property, Group( "#align.group.action" ), Title( "#align.setting.action" ), Description( "#align.tip.action" ), Order( 10 )]
	public AlignActionMode Action
	{
		get { return tool.Action; }
		set { tool.Action = value; }
	}

	[Property, Group( "#align.group.action" ), Title( "#align.setting.source" ), Description( "#align.tip.source" ), Order( 11 ), Range( 0, 64 ), Step( 1 )]
	public int SourceSlot
	{
		get { return tool.SourceSlot; }
		set { tool.SourceSlot = value; }
	}

	[Property, Group( "#align.group.action" ), Title( "#align.setting.target" ), Description( "#align.tip.target" ), Order( 12 ), Range( 0, 64 ), Step( 1 )]
	public int TargetSlot
	{
		get { return tool.TargetSlot; }
		set { tool.TargetSlot = value; }
	}

	[Property, Group( "#align.group.lines" ), Title( "#align.setting.move_onto" ), Description( "#align.tip.move_onto" ), Order( 20 )]
	public bool MoveOntoLine
	{
		get { return tool.MoveOntoLine; }
		set { tool.MoveOntoLine = value; }
	}

	[Property, Group( "#align.group.lines" ), Title( "#align.setting.reverse" ), Description( "#align.tip.reverse" ), Order( 21 )]
	public bool ReverseLine
	{
		get { return tool.ReverseLine; }
		set { tool.ReverseLine = value; }
	}

	[Property, Group( "#align.group.lines" ), Title( "#align.setting.rotate_angle" ), Description( "#align.tip.rotate_angle" ), Order( 22 ), Range( -180, 180 ), Step( 0.5f )]
	public float RotateAngle
	{
		get { return tool.RotateAngle; }
		set { tool.RotateAngle = value; }
	}

	[Property, Group( "#align.group.grid" ), Title( "#align.setting.grid_size" ), Description( "#align.tip.grid_size" ), Order( 30 ), Range( 0.125f, 64 ), Step( 0.125f )]
	public float GridSize
	{
		get { return tool.GridSize; }
		set { tool.GridSize = value; }
	}

	[Property, Group( "#align.group.grid" ), Title( "#align.setting.grid_angle" ), Description( "#align.tip.grid_angle" ), Order( 31 ), Range( 0, 90 ), Step( 1 )]
	public float GridAngle
	{
		get { return tool.GridAngle; }
		set { tool.GridAngle = value; }
	}

	[Property, Group( "#align.group.offset" ), Title( "#align.setting.space" ), Description( "#align.tip.space" ), Order( 42 )]
	public AlignSpace Space
	{
		get { return tool.Space; }
		set { tool.Space = value; }
	}

	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_direction" ), Description( "#align.tip.nudge_direction" ), Order( 50 )]
	public AlignNudgeDirection NudgeDirection
	{
		get { return tool.NudgeDirection; }
		set { tool.NudgeDirection = value; }
	}

	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_step" ), Description( "#align.tip.nudge_step" ), Order( 51 ), Range( 0.125f, 16 ), Step( 0.125f )]
	public float NudgeStep
	{
		get { return tool.NudgeStep; }
		set { tool.NudgeStep = value; }
	}

	[Property, Group( "#align.group.nudge" ), Title( "#align.setting.nudge_angle" ), Description( "#align.tip.nudge_angle" ), Order( 52 ), Range( 0.5f, 45 ), Step( 0.5f )]
	public float NudgeAngle
	{
		get { return tool.NudgeAngle; }
		set { tool.NudgeAngle = value; }
	}
}
