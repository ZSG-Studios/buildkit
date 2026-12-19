//
// Host only. The undo bundles still watched: swept a budget of roots per tick, looked up by their object
// when an undo runs, and hung under one hidden root object per scene that carries the one undo listener.
//

/// <summary>
/// Host only. The bundles still watched, where the sweep stopped, and a lookup from each bundle's object.
/// </summary>
public sealed class BlueprintUndoSweep
{
	readonly List<BlueprintUndoBundle> bundles = new();
	readonly Dictionary<GameObject, BlueprintUndoBundle> byObject = new();
	int cursor;
	GameObject root;

	/// <summary>
	/// How many bundles are watched.
	/// </summary>
	public int Count => bundles.Count;

	/// <summary>
	/// How many bundles can be found by their object.
	/// </summary>
	public int Indexed => byObject.Count;

	/// <summary>
	/// Starts watching <paramref name="bundle"/>.
	/// </summary>
	public void Add( BlueprintUndoBundle bundle )
	{
		bundles.Add( bundle );
		if ( bundle.Holder is not null ) byObject[bundle.Holder] = bundle;
	}

	/// <summary>
	/// Stops finding <paramref name="bundle"/> by its object. The sweep drops it once it is gone.
	/// </summary>
	public void Forget( BlueprintUndoBundle bundle )
	{
		if ( bundle is null ) return;

		var go = bundle.Holder;
		if ( go is not null && byObject.TryGetValue( go, out var found ) && found == bundle ) byObject.Remove( go );
	}

	/// <summary>
	/// The live bundle whose object is <paramref name="go"/>, or null.
	/// </summary>
	public BlueprintUndoBundle Find( GameObject go )
	{
		if ( go is null || !byObject.TryGetValue( go, out var bundle ) ) return null;

		return bundle.IsValid() ? bundle : null;
	}

	/// <summary>
	/// The hidden object every bundle in <paramref name="scene"/> hangs under, with the one undo listener
	/// on it. Made on first use, and again if it was removed or the scene changed.
	/// </summary>
	public GameObject Root( Scene scene )
	{
		if ( root.IsValid() && !root.IsDestroyed && root.Scene == scene ) return root;

		// Once per scene (or after scripts reload): adopt a root already there rather than add another.
		foreach ( var child in scene.Children )
		{
			if ( !child.IsValid() || child.IsDestroyed || !child.Tags.Has( "blueprint_undo_root" ) ) continue;
			if ( child.GetComponent<BlueprintUndoListener>() is null ) continue;

			root = child;
			return root;
		}

		root = new GameObject( scene, true, "blueprint undo" );
		root.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		root.NetworkMode = NetworkMode.Never;
		root.Tags.Add( "blueprint_undo_root" );
		root.AddComponent<BlueprintUndoListener>();
		return root;
	}

	/// <summary>
	/// Checks up to <paramref name="budget"/> roots, a bundle at a time from where the last sweep
	/// stopped, visiting each bundle at most once. Returns how many it checked.
	/// </summary>
	public int Run( int budget )
	{
		var done = 0;
		var visits = bundles.Count;
		while ( done < budget && bundles.Count > 0 && visits-- > 0 )
		{
			if ( cursor >= bundles.Count ) cursor = 0;

			var bundle = bundles[cursor];
			if ( !bundle.IsValid() || bundle.GameObject.IsDestroyed )
			{
				Forget( bundle );
				bundles[cursor] = bundles[bundles.Count - 1];
				bundles.RemoveAt( bundles.Count - 1 );
				continue;
			}

			done += bundle.Check( budget - done );
			cursor++;
		}

		return done;
	}
}
