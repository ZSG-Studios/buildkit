/// <summary>
/// The host side of Stack, as hooks. The tool is shared, but the work and the rules run only on
/// the host, in Server/StackServerHost.server.csx, which fills these in when it loads. Clients never
/// have that file, so on a client every hook is null.
/// </summary>
public sealed class StackHostHooks
{
	/// <summary>
	/// Starts a stack of copies of the prop behind a target for a player. Returns null when the stack
	/// was queued, or why it was refused. The copies are placed over the next ticks, and
	/// <see cref="StackJobEvents"/> reports each one.
	/// </summary>
	public System.Func<StackStart, StackRefusal> Start { get; set; }

	/// <summary>
	/// The most copies one stack may have right now (the policy's limit), or 0 for no limit.
	/// </summary>
	public System.Func<int> MaxPerStack { get; set; }

	/// <summary>
	/// An undo removed a big stack's <see cref="StackUndoBundle"/>: the host removes its copies (a few
	/// at once, the rest over the next steps). Returns whether it handled them; when the hook is null or
	/// returns false the bundle removes its copies itself.
	/// </summary>
	public System.Func<StackUndoBundle, bool> Removed { get; set; }
}

/// <summary>
/// Where shared code reaches the host side of Stack.
/// </summary>
public static class StackHost
{
	static readonly StackHostHooks hooks = new();

	/// <summary>
	/// The host hooks. Set on the host by Server/StackServerHost.server.csx, unset on clients.
	/// </summary>
	public static StackHostHooks Hooks() => hooks;
}
