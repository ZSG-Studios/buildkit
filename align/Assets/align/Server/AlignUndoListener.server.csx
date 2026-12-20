/// <summary>
/// Host only. The one <see cref="Global.IUndoEvents"/> listener for every Align undo marker in its
/// scene, on the hidden root the markers hang under (<see cref="AlignUndoIndex.Root"/>). Each undo, by
/// anyone, costs one lookup per object it removed instead of one call per marker.
/// </summary>
public sealed class AlignUndoListener : Component, Global.IUndoEvents
{
	protected override void OnDestroy()
	{
		AlignServerHost.Undo().ReleaseRoot( GameObject );
		base.OnDestroy();
	}

	/// <summary>
	/// An undo has run: the markers it removed put their objects back.
	/// </summary>
	public void OnUndone( UndoEvent e )
	{
		AlignServerHost.Undo().Undone( e );
	}
}
