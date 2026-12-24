/// <summary>
/// The host side of Stack. The tool is shared, but the work and the rules run only on the host:
/// Server/StackServerHost.server.csx answers these with an override of each.
/// </summary>
public class StackHostApi
{
	/// <summary>
	/// Starts a stack of copies of the prop behind a target for a player. Returns null when the stack
	/// was queued, or why it was refused. The copies are placed over the next ticks, and
	/// <see cref="StackJobEvents"/> reports each one.
	/// </summary>
	public virtual StackRefusal Start( StackStart start ) => StackRefusal.Of( "stack.refuse.unavailable" );

	/// <summary>
	/// The player's copy ceiling, reduced by any stricter server policy.
	/// </summary>
	public virtual int MaxPerStack() => StackRequest.MaxCount;

	/// <summary>
	/// An undo removed a big stack's <see cref="StackUndoBundle"/>: the host removes its copies (a few
	/// at once, the rest over the next steps). Returns whether it handled them.
	/// </summary>
	public virtual bool Removed( StackUndoBundle bundle ) => false;
}

/// <summary>
/// The host side of Stack, as hooks. Shared code calls these methods; they forward to <see cref="Host"/>,
/// which only the host has. No delegate is stored: a hotload moves a live script object to the rebuilt
/// types, but drops a stored delegate whose signature names one.
/// </summary>
public sealed class StackHostHooks
{
	/// <summary>The host side, or null on a client.</summary>
	public StackHostApi Host { get; set; }

	public StackRefusal Start( StackStart start ) =>
		Host is null ? StackRefusal.Of( "stack.refuse.unavailable" ) : Host.Start( start );

	public int MaxPerStack() => Host is null ? StackRequest.MaxCount : Host.MaxPerStack();

	/// <summary>False without a host: the bundle then removes its copies itself.</summary>
	public bool Removed( StackUndoBundle bundle ) => Host is not null && Host.Removed( bundle );
}

/// <summary>
/// Where shared code reaches the host side of Stack.
/// </summary>
public static class StackHost
{
	static readonly StackHostHooks hooks = new();

	/// <summary>
	/// The host hooks. <see cref="StackHostHooks.Host"/> is set on the host by
	/// Server/StackServerHost.server.csx and null on clients.
	/// </summary>
	public static StackHostHooks Hooks() => hooks;
}
