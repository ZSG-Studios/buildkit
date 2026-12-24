/// <summary>
/// What Surface can change: a networked prop's root with model renderers. Never the map or a player.
/// </summary>
public static class SurfaceTargets
{
	/// <summary>The root Surface would change for <paramref name="hit"/>, or null.</summary>
	public static GameObject Root( GameObject hit )
	{
		if ( !hit.IsValid() ) return null;
		var root = hit.Network?.RootGameObject ?? hit;
		if ( !root.IsValid() || root is Scene ) return null;
		if ( ToolMode.IsWorldObject( root ) || root.Tags.Has( "player" ) || root.GetComponentInParent<Player>().IsValid() ) return null;
		if ( root.IsDestroyed || ( root.Flags & GameObjectFlags.NotSaved ) != 0 ) return null;
		return Renderers( root ).Count > 0 ? root : null;
	}

	/// <summary>The model renderers of <paramref name="root"/>, leaving out any that belong to a player.</summary>
	public static List<ModelRenderer> Renderers( GameObject root )
	{
		var found = new List<ModelRenderer>();
		foreach ( var renderer in root.GetComponentsInChildren<ModelRenderer>() )
			if ( !renderer.GetComponentInParent<Player>().IsValid() ) found.Add( renderer );
		return found;
	}
}
