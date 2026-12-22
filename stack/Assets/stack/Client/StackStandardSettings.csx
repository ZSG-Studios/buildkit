/// <summary>
/// The ordinary settings shown alongside the axis editor. Forward directly to the
/// supplied tool so live settings and isolated preset drafts each keep their own values.
/// </summary>
public sealed class StackStandardSettings
{
	readonly StackTool tool;

	public StackStandardSettings( StackTool target )
	{
		tool = target;
	}

	[Property, Range( 1, 10 ), Step( 1 ), Title( "#stack.setting.count" ), Description( "#stack.tip.count" ), Group( "#stack.group.layout" ), Order( 0 )]
	public int Count
	{
		get { return tool.Count; }
		set { tool.Count = value; }
	}

	[Property, Title( "#stack.setting.direction" ), Description( "#stack.tip.direction" ), Group( "#stack.group.layout" ), Order( 1 )]
	public StackDirection Direction
	{
		get { return tool.Direction; }
		set { tool.Direction = value; }
	}

	[Property, Title( "#stack.setting.space" ), Description( "#stack.tip.space" ), Group( "#stack.group.layout" ), Order( 2 )]
	public StackSpace Space
	{
		get { return tool.Space; }
		set { tool.Space = value; }
	}

	[Property, Title( "#stack.setting.per_item" ), Description( "#stack.tip.per_item" ), Group( "#stack.group.layout" ), Order( 5 )]
	public bool RotatePerItem
	{
		get { return tool.RotatePerItem; }
		set { tool.RotatePerItem = value; }
	}

	[Property, Title( "#stack.setting.freeze" ), Description( "#stack.tip.freeze" ), Group( "#stack.group.options" ), Order( 10 )]
	public bool Freeze
	{
		get { return tool.Freeze; }
		set { tool.Freeze = value; }
	}

	[Property, Title( "#stack.setting.weld" ), Description( "#stack.tip.weld" ), Group( "#stack.group.options" ), Order( 11 )]
	public StackWeld Weld
	{
		get { return tool.Weld; }
		set { tool.Weld = value; }
	}

	[Property, Title( "#stack.setting.nocollide" ), Description( "#stack.tip.nocollide" ), Group( "#stack.group.options" ), Order( 12 )]
	public bool NoCollide
	{
		get { return tool.NoCollide; }
		set { tool.NoCollide = value; }
	}

	[Property, Title( "#stack.setting.copy_material" ), Description( "#stack.tip.copy_material" ), Group( "#stack.group.options" ), Order( 13 )]
	public bool CopyMaterial
	{
		get { return tool.CopyMaterial; }
		set { tool.CopyMaterial = value; }
	}

	[Property, Title( "#stack.setting.copy_colour" ), Description( "#stack.tip.copy_colour" ), Group( "#stack.group.options" ), Order( 14 )]
	public bool CopyColour
	{
		get { return tool.CopyColour; }
		set { tool.CopyColour = value; }
	}

	[Property, Title( "#stack.setting.copy_physics" ), Description( "#stack.tip.copy_physics" ), Group( "#stack.group.options" ), Order( 15 )]
	public bool CopyPhysics
	{
		get { return tool.CopyPhysics; }
		set { tool.CopyPhysics = value; }
	}
}
