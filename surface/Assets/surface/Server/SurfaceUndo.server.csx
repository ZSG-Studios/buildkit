/// <summary>
/// The undo entries of Surface changes: one hidden marker object per change, under one hidden root per
/// scene that carries the only <see cref="SurfaceUndoListener"/>.
/// </summary>
public static class SurfaceUndo
{
	const string RootTag = "surface_undo";

	/// <summary>The most changes one player can take back; Sandbox's own history holds no more.</summary>
	public const int MaxPerPlayer = 128;

	sealed class SurfaceUndoState
	{
		public readonly Dictionary<GameObject, SurfaceUndoMarker> Markers = new();
		public readonly List<GameObject> Order = new();
		public GameObject Root;
	}

	static readonly SurfaceUndoState state = new();

	/// <summary>A new marker that puts <paramref name="target"/> back to <paramref name="before"/>.</summary>
	public static GameObject Create( GameObject target, string before, string after, Connection caller )
	{
		var go = new GameObject( Root( target.Scene ), true, "surface undo" );
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;

		var marker = go.AddComponent<SurfaceUndoMarker>();
		marker.Target = target;
		marker.Before = before;
		marker.After = after;
		marker.Caller = caller;
		state.Markers[go] = marker;
		state.Order.Add( go );
		Prune( caller );
		return go;
	}

	/// <summary>How many changes <paramref name="caller"/> can still take back.</summary>
	public static int Count( Connection caller ) => state.Markers.Values.Count( x => x.IsValid() && x.Caller == caller );

	// Drop the markers nothing can use any more, then the newcomer's oldest past the cap. Sandbox skips an
	// undo step whose object is gone.
	static void Prune( Connection newest )
	{
		var connected = Connection.All.ToList();
		var kept = 0;
		for ( var i = state.Order.Count - 1; i >= 0; i-- )
		{
			var go = state.Order[i];
			var found = state.Markers.TryGetValue( go, out var marker );
			var useful = found && marker.IsValid() && marker.Target.IsValid() && connected.Contains( marker.Caller );
			if ( useful && marker.Caller == newest ) useful = ++kept <= MaxPerPlayer;
			if ( useful ) continue;

			state.Order.RemoveAt( i );
			state.Markers.Remove( go );
			if ( go.IsValid() ) go.DestroyImmediate();
		}
	}

	/// <summary>The scene is closing: let go of everything that holds its objects.</summary>
	public static void Release( GameObject closing )
	{
		if ( (object)state.Root != (object)closing ) return;
		state.Root = null;
		state.Markers.Clear();
		state.Order.Clear();
		SurfaceServerHost.Clear();
	}

	public static void Undone( UndoEvent e )
	{
		if ( e?.Objects is null ) return;

		foreach ( var go in e.Objects )
		{
			if ( go is null || !state.Markers.TryGetValue( go, out var marker ) ) continue;
			state.Markers.Remove( go );
			if ( marker.IsValid() ) SurfaceServerHost.Revert( marker.Target, marker.Before, marker.After, marker.Caller );
		}
	}

	static GameObject Root( Scene scene )
	{
		if ( state.Root.IsValid() && !state.Root.IsDestroyed && state.Root.Scene == scene ) return state.Root;

		// Once per scene, or after a script reload: adopt a root already there.
		state.Markers.Clear();
		state.Order.Clear();
		foreach ( var child in scene.Children )
		{
			if ( !child.IsValid() || child.IsDestroyed || !child.Tags.Has( RootTag ) ) continue;
			if ( child.GetComponent<SurfaceUndoListener>() is null ) continue;
			state.Root = child;
			return child;
		}

		var root = new GameObject( scene, true, "surface undo root" );
		root.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved | GameObjectFlags.Hidden;
		root.NetworkMode = NetworkMode.Never;
		root.Tags.Add( RootTag );
		root.AddComponent<SurfaceUndoListener>();
		state.Root = root;
		return root;
	}
}
