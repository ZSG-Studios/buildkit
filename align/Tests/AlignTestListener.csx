/// <summary>
/// Test helper: listens to tool actions the way a host game would. It can cancel them and counts the
/// ones that started and the post tool actions. Not a test itself (the runner only calls classes
/// whose name ends in Tests).
/// </summary>
public sealed class AlignTestListener : Component, IToolActionEvents
{
	/// <summary>
	/// Cancel every tool action.
	/// </summary>
	public bool Cancel { get; set; }

	/// <summary>
	/// How many tool actions started.
	/// </summary>
	public int Started { get; set; }

	/// <summary>
	/// How many post tool actions fired.
	/// </summary>
	public int Posted { get; set; }

	/// <summary>
	/// The input of the last tool action that started.
	/// </summary>
	public ToolInput LastInput { get; set; }

	public void OnToolAction( IToolActionEvents.ActionData e )
	{
		Started++;
		LastInput = e.Input;
		if ( Cancel ) e.Cancelled = true;
	}

	public void OnPostToolAction( IToolActionEvents.PostActionData e )
	{
		Posted++;
	}
}
