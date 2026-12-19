/// <summary>
/// Test-only scene listener: counts tool actions from every addon's tools, remembers what the last
/// finished action created, and what each undo removed (without holding the undo back).
/// </summary>
public sealed class BuildkitTestListener : Component, IToolActionEvents, Global.IUndoEvents
{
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
	public List<GameObject> Created { get; set; } = new();

	/// <summary>
	/// What the last undo removed.
	/// </summary>
	public List<GameObject> Undone { get; set; } = new();

	/// <summary>
	/// The name of the last undo entry.
	/// </summary>
	public string UndoName { get; set; }

	/// <summary>
	/// How many undos ran.
	/// </summary>
	public int Undos { get; set; }

	public void OnToolAction( IToolActionEvents.ActionData e )
	{
		Started++;
	}

	public void OnPostToolAction( IToolActionEvents.PostActionData e )
	{
		Posted++;
		Created = e.CreatedObjects?.ToList() ?? new List<GameObject>();
	}

	public void OnUndone( UndoEvent e )
	{
		Undos++;
		Undone = e.Objects?.ToList() ?? new List<GameObject>();
		UndoName = e.Name;
	}
}
