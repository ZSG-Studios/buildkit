/// <summary>
/// Which way a stack grows from the prop it copies. Front, left and up are the prop's (or the
/// world's) forward, left and up axes, depending on <see cref="StackSpace"/>.
/// </summary>
public enum StackDirection
{
	[Title( "#stack.direction.up" )] Up,
	[Title( "#stack.direction.down" )] Down,
	[Title( "#stack.direction.front" )] Front,
	[Title( "#stack.direction.back" )] Back,
	[Title( "#stack.direction.left" )] Left,
	[Title( "#stack.direction.right" )] Right
}
