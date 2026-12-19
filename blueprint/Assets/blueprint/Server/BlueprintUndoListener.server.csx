/// <summary>
/// Host only. The one <see cref="Global.IUndoEvents"/> listener for every Blueprint undo bundle in its
/// scene, on the hidden root the bundles hang under. Each undo, by anyone, costs one lookup per object it
/// removed instead of one call per bundle.
/// </summary>
public sealed class BlueprintUndoListener : Component, Global.IUndoEvents
{
	/// <summary>
	/// An undo has run: the bundles it removed remove their roots.
	/// </summary>
	public void OnUndone( UndoEvent e )
	{
		BlueprintUndoBundle.Undone( e );
	}
}
