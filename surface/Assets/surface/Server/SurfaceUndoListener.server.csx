/// <summary>
/// Host only. The one <see cref="Global.IUndoEvents"/> listener for every Surface undo marker in its
/// scene, on the hidden root the markers hang under (<see cref="SurfaceUndo.Root"/>).
/// </summary>
public sealed class SurfaceUndoListener : Component, Global.IUndoEvents
{
	protected override void OnDestroy()
	{
		SurfaceUndo.Release( GameObject );
		base.OnDestroy();
	}

	/// <summary>
	/// An undo has run: the markers it removed put their props back.
	/// </summary>
	public void OnUndone( UndoEvent e )
	{
		SurfaceUndo.Undone( e );
	}
}
