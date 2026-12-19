/// <summary>
/// Test-only scene listener: counts tool actions (and can cancel them, as a host game's rules
/// would), remembers what the last finished action created, and what the last undo removed.
/// </summary>
public sealed class CircuitTestListener : Component, IToolActionEvents, Global.IUndoEvents
{
	/// <summary>
	/// When true, every tool action is cancelled in OnToolAction.
	/// </summary>
	public bool Cancel { get; set; }

	/// <summary>
	/// How many tool actions started.
	/// </summary>
	public int Started { get; set; }

	/// <summary>
	/// How many tool actions finished.
	/// </summary>
	public int Posted { get; set; }

	/// <summary>
	/// What the last finished tool action created.
	/// </summary>
	public List<GameObject> Created { get; set; }

	/// <summary>
	/// What the last undo removed.
	/// </summary>
	public List<GameObject> Undone { get; set; }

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

	public void OnUndone( UndoEvent e )
	{
		Undone = e.Objects;
	}
}
