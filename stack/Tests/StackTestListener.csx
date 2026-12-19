/// <summary>
/// Test helper: listens to tool actions and undos the way a host game would. It can cancel tool
/// actions, records the post tool actions, and holds back undos (recording what they would remove)
/// so a test can see an undo entry without anything being destroyed. Test-only, never published.
/// </summary>
public sealed class StackTestListener : Component, IToolActionEvents, Global.IUndoEvents
{
	/// <summary>
	/// Hold back every undo (record it without removing anything). On by default.
	/// </summary>
	public bool Hold { get; set; } = true;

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
	/// The created objects of the last post tool action.
	/// </summary>
	public List<GameObject> Created { get; set; }

	/// <summary>
	/// The objects the last undo would have removed.
	/// </summary>
	public List<GameObject> Undone { get; set; }

	/// <summary>
	/// The name of the last undo entry.
	/// </summary>
	public string UndoName { get; set; }

	public void OnToolAction( IToolActionEvents.ActionData e )
	{
		Started++;
		if ( Cancel ) e.Cancelled = true;
	}

	public void OnPostToolAction( IToolActionEvents.PostActionData e )
	{
		Posted++;
		Created = e.CreatedObjects;
	}

	public void OnUndo( UndoEvent e )
	{
		Undone = e.Objects.ToList();
		UndoName = e.Name;
		if ( Hold ) e.Cancelled = true;
	}
}
