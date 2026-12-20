//
// The undo bundles still watched: swept a budget of copies per tick, looked up by their object when an
// undo runs, and hung under one hidden root object per scene that carries the one undo listener.
//

/// <summary>
/// The bundles still watched, where the sweep stopped, and a lookup from each bundle's object. Each
/// tick the host checks a budget of bundled copies, so a bundle whose copies are all gone removes itself.
/// </summary>
public sealed class StackUndoSweep
{
	readonly List<StackUndoBundle> bundles = new();
	readonly Dictionary<GameObject, StackUndoBundle> byObject = new();
	int cursor;
	GameObject root;

	/// <summary>
	/// How many bundles are watched.
	/// </summary>
	public int Count => bundles.Count;

	/// <summary>
	/// No more sweep ticks are needed to release bundles from a closing scene.
	/// </summary>
	public void ReleaseRoot( GameObject closing )
	{
		if ( closing is null ) return;
		if ( (object)root == (object)closing ) root = null;
		bundles.RemoveAll( bundle =>
		{
			if ( (object)bundle.UndoRoot != (object)closing ) return false;
			Forget( bundle );
			return true;
		} );
		if ( cursor >= bundles.Count ) cursor = 0;
	}

	/// <summary>
	/// How many bundles can be found by their object.
	/// </summary>
	public int Indexed => byObject.Count;

	/// <summary>
	/// How many objects undos have looked up (lifetime): one per object an undo removed, however many
	/// bundles there are. For tests and diagnostics.
	/// </summary>
	public long Lookups { get; set; }

	/// <summary>
	/// Starts watching <paramref name="bundle"/>.
	/// </summary>
	public void Add( StackUndoBundle bundle )
	{
		if ( bundle is null ) return;

		bundles.Add( bundle );
		if ( bundle.Holder is not null ) byObject[bundle.Holder] = bundle;
	}

	/// <summary>
	/// Stops finding <paramref name="bundle"/> by its object. The sweep drops it once it is gone.
	/// </summary>
	public void Forget( StackUndoBundle bundle )
	{
		if ( bundle is null ) return;

		var go = bundle.Holder;
		if ( go is not null && byObject.TryGetValue( go, out var found ) && found == bundle ) byObject.Remove( go );
	}

	/// <summary>
	/// The live bundle whose object is <paramref name="go"/>, or null: one lookup.
	/// </summary>
	public StackUndoBundle Find( GameObject go )
	{
		Lookups++;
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
			if ( !child.IsValid() || child.IsDestroyed || !child.Tags.Has( StackUndoListener.RootTag ) ) continue;
			if ( child.GetComponent<StackUndoListener>() is null ) continue;

			root = child;
			return root;
		}

		root = new GameObject( scene, true, StackUndoListener.ObjectName );
		root.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		root.NetworkMode = NetworkMode.Never;
		root.Tags.Add( StackUndoListener.RootTag );
		root.AddComponent<StackUndoListener>();
		return root;
	}

	/// <summary>
	/// Checks up to <paramref name="budget"/> copies, a bundle at a time from where the last sweep
	/// stopped, visiting each bundle at most once. Bundles that are gone are dropped. Returns how many
	/// it checked.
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

			done += bundle.Check( budget - done, bundle.Filling );
			cursor++;
		}

		return done;
	}
}
