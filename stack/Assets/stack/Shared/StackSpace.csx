/// <summary>
/// The frame a stack's direction and offset are measured in.
/// </summary>
public enum StackSpace
{
	/// <summary>
	/// The prop's own axes, so a tilted prop stacks along its tilt.
	/// </summary>
	[Title( "#stack.space.prop" )] Prop,

	/// <summary>
	/// The world's axes, so up is always straight up.
	/// </summary>
	[Title( "#stack.space.world" )] World
}
