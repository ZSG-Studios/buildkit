//
// Host only. Chooses the objects a copy takes, using Sandbox's LinkedGameObjectBuilder for everything
// joined, linked (ManualLink, which also carries wires) or no-collided together.
//

/// <summary>
/// Connected and area selection.
/// </summary>
public static class BlueprintSelector
{
	/// <summary>
	/// The root of <paramref name="target"/> and every root joined, linked or wired to it that
	/// <paramref name="canAccess"/> allows.
	/// </summary>
	public static List<GameObject> Connected( GameObject target, System.Func<GameObject, bool> canAccess )
	{
		var builder = new LinkedGameObjectBuilder { RejectPlayers = true };
		builder.AddConnected( target );
		return Filter( builder.Objects, canAccess );
	}

	/// <summary>
	/// Every spawned root object (one with an owner record) whose origin is inside <paramref name="box"/>,
	/// and with <paramref name="connected"/> also everything joined, linked or wired to those.
	/// </summary>
	public static List<GameObject> Area( Scene scene, BBox box, bool connected, System.Func<GameObject, bool> canAccess )
	{
		var builder = new LinkedGameObjectBuilder { RejectPlayers = true };
		if ( !scene.IsValid() ) return new List<GameObject>();

		foreach ( var root in scene.Children.ToArray() )
		{
			if ( !IsSpawned( root ) || !box.Contains( root.WorldPosition ) ) continue;
			if ( !canAccess( root ) ) continue;

			if ( connected ) builder.AddConnected( root );
			else builder.Add( root );
		}

		return Filter( builder.Objects, canAccess );
	}

	/// <summary>
	/// The selection box for an area copy around <paramref name="center"/>, with its edge clamped to
	/// 1 .. <paramref name="maxSize"/>.
	/// </summary>
	public static BBox AreaBox( Vector3 center, float size, float maxSize )
	{
		var edge = float.IsNaN( size ) ? 1f : Math.Clamp( size, 1f, Math.Max( 1f, maxSize ) );
		return BBox.FromPositionAndSize( center, edge );
	}

	// Map objects, the scene's own systems and loose editor objects have no owner record.
	static bool IsSpawned( GameObject root )
	{
		return root.IsValid() && !root.IsDestroyed && !ToolMode.IsWorldObject( root )
			&& root.GetComponent<Ownable>( true ).IsValid();
	}

	static List<GameObject> Filter( List<GameObject> objects, System.Func<GameObject, bool> canAccess )
	{
		var result = new List<GameObject>();
		foreach ( var go in objects )
		{
			if ( !go.IsValid() || go.IsDestroyed || ToolMode.IsWorldObject( go ) ) continue;
			if ( go.Tags.Has( "player" ) || go.FindPlayer().IsValid() ) continue;
			if ( !canAccess( go ) || BlueprintBlocklist.FindBlocked( go ) is not null ) continue;

			result.Add( go );
		}

		return result;
	}
}
