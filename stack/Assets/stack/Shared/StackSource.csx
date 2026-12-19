/// <summary>
/// Finds the prop a stack copies from whatever the toolgun hit.
/// </summary>
public static class StackSource
{
	/// <summary>
	/// The object carrying the prop that <paramref name="hit"/> is part of (itself or an ancestor), or
	/// null when there is no prop with a usable model, or it is part of the world or a player.
	/// </summary>
	public static GameObject Find( GameObject hit )
	{
		if ( !hit.IsValid() ) return null;
		if ( ToolMode.IsWorldObject( hit ) || hit.Tags.Has( "player" ) ) return null;

		var prop = hit.GetComponentInParent<Prop>( true );
		if ( !prop.IsValid() || prop.Model is null || prop.Model.IsError ) return null;

		var root = prop.GameObject;
		if ( ToolMode.IsWorldObject( root ) || root.Tags.Has( "player" ) ) return null;

		return root;
	}

	/// <summary>
	/// The local bounds stacking uses for a prop: its model's render bounds.
	/// </summary>
	public static BBox Bounds( GameObject source ) => source.GetComponent<Prop>().Model.Bounds;
}
