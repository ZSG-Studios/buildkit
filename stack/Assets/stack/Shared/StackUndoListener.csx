/// <summary>
/// The one <see cref="Global.IUndoEvents"/> listener for every Stack undo bundle in its scene, on the
/// hidden root the bundles hang under (made by <see cref="StackUndoBundle.Root"/>). Each undo, by
/// anyone, costs one lookup per object it removed instead of one call per bundle.
/// </summary>
public sealed class StackUndoListener : Component, Global.IUndoEvents
{
	/// <summary>
	/// The name of the root object.
	/// </summary>
	public const string ObjectName = "stack undo root";

	/// <summary>
	/// The tag on the root object, so a reload adopts the root already there.
	/// </summary>
	public const string RootTag = "stack_undo_root";

	protected override void OnDestroy()
	{
		StackUndoBundle.ReleaseRoot( GameObject );
		base.OnDestroy();
	}

	/// <summary>
	/// An undo has run: the bundles it removed remove their copies.
	/// </summary>
	public void OnUndone( UndoEvent e )
	{
		StackUndoBundle.Undone( e );
	}
}
