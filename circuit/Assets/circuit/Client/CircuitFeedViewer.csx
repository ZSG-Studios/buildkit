new CircuitFeedViewer().Publish();

/// <summary>Zero-based pages of local, owner-authorized sources. Cache IDs only, never scenes or players.</summary>
public sealed class CircuitFeedViewer
{
	/// <summary>A script reload, as when an add-on's Extender part loads, can leave the published callbacks dead or old,
	/// so each camera or monitor publishes them again, and every camera keeps them fresh.</summary>
	public static void Republish() => local.Publish();

	/// <summary>Publishes again once a frame, however many cameras call it. No callback outlives a reload by more.</summary>
	public static void Renew()
	{
		if ( RealTime.Now == local.renewed ) return;
		local.Publish();
	}

	// These game-context delegates retain no viewer, camera, player or scene.
	public void Publish()
	{
		var store = Game.Scripting.Globals;
		System.Func<int> count = () => Count();
		System.Func<Component, int, int, Texture> picture = ( Component viewer, int page, int slot ) => Picture( viewer, page, slot );
		System.Func<int, int, string> caption = ( int page, int slot ) => Caption( page, slot );
		System.Action<Component> close = ( Component viewer ) => Close( viewer );
		store.Set( "buildkit.feeds.v1.count", count );
		store.Set( "buildkit.feeds.v1.picture", picture );
		store.Set( "buildkit.feeds.v1.caption", caption );
		store.Set( "buildkit.feeds.v1.close", close );
		renewed = RealTime.Now;
		store.Set<double>( "buildkit.feeds.v1.at", renewed );
	}

	static readonly CircuitFeedViewer local = new();
	readonly List<Guid> ids = new();
	Guid owner;
	double next;
	double renewed = -1;

	public static bool Owned( CircuitFeedCamera feed ) =>
		CircuitGameItems.Allows( "display.camera" ) && feed.IsValid() && feed.Active && !feed.GameObject.IsDestroyed && feed.Scene == Game.ActiveScene &&
		Connection.Local != null && Connection.Local.Id != Guid.Empty && feed.Owner == Connection.Local;

	public static int Count()
	{
		var scene = Game.ActiveScene;
		var owner = Connection.Local?.Id ?? Guid.Empty;
		if ( !CircuitGameItems.Allows( "display.camera" ) || !scene.IsValid() || scene.IsDestroyed || owner == Guid.Empty || !scene.Camera.IsValid() )
		{
			local.ids.Clear();
			local.owner = Guid.Empty;
			return 0;
		}
		var now = Time.NowDouble;
		if ( local.owner == owner && now < local.next && local.next - now <= 0.25 ) return local.ids.Count;
		local.owner = owner;
		local.next = now + 0.25;
		local.ids.Clear();
		foreach ( var camera in scene.GetAllComponents<CircuitFeedCamera>() )
			if ( Owned( camera ) ) local.ids.Add( camera.GameObject.Id );
		local.ids.Sort();
		return local.ids.Count;
	}

	static CircuitFeedCamera Resolve( int page, int slot )
	{
		if ( page < 0 || slot < 0 || slot >= CircuitMonitorView.Limit || page > local.ids.Count / CircuitMonitorView.Limit ) return null;
		var index = page * CircuitMonitorView.Limit + slot;
		if ( index >= local.ids.Count ) return null;
		var go = CircuitWireRegistry.Find( local.ids[index] );
		if ( !go.IsValid() || go.IsDestroyed ) return null;
		var feed = go.GetComponent<CircuitFeedCamera>();
		return Owned( feed ) ? feed : null;
	}

	public static string Caption( int page, int slot )
	{
		var feed = Resolve( page, slot );
		if ( !feed.IsValid() ) return "";
		// CleanLabel removes leading # from user text. Only the generated short ID uses this marker.
		return string.IsNullOrEmpty( feed.WireLabel ) ? "#" + feed.WireUUID.Substring( 0, 8 ) : feed.WireLabel;
	}

	public static Texture Picture( Component viewer, int page, int slot )
	{
		if ( !viewer.IsValid() || !viewer.Active || viewer.Scene != Game.ActiveScene ) return null;
		CircuitMonitorView.BeginViewer( viewer );
		return CircuitMonitorView.ViewerPicture( viewer, slot, Resolve( page, slot ) );
	}

	public static void Close( Component viewer )
	{
		CircuitMonitorView.EndViewer( viewer );
		local.ids.Clear();
		local.owner = Guid.Empty;
	}
}
