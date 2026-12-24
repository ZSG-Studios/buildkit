/// <summary>
/// Optional local camera provider. Pages and slots are zero-based. Only the provider knows
/// which feeds this player owns. A standalone tablet has no feeds and sends no requests.
/// </summary>
public sealed class AccessTabletHooks
{
	// Read only engine types. A game without a camera provider has an empty display.
	public static AccessTabletHooks State()
	{
		var store = Game.Scripting.Globals;
		return new AccessTabletHooks
		{
			Count = store.Get<System.Func<int>>( "buildkit.feeds.v1.count", null ),
			Picture = store.Get<System.Func<Component, int, int, Texture>>( "buildkit.feeds.v1.picture", null ),
			Caption = store.Get<System.Func<int, int, string>>( "buildkit.feeds.v1.caption", null ),
			Close = store.Get<System.Action<Component>>( "buildkit.feeds.v1.close", null )
		};
	}

	/// <summary>Whether the functions may be called. A provider that stamps the time it published them, as Circuit's
	/// cameras do every frame, has no camera left once the stamp is old, and a script reload may have ended them.</summary>
	public bool Ready()
	{
		if ( Count == null || Picture == null || Caption == null || Close == null ) return false;
		var at = Game.Scripting.Globals.Get<double>( "buildkit.feeds.v1.at", -1 );
		return at < 0 || RealTime.Now - at < 0.5;
	}

	public System.Func<int> Count { get; set; }
	public System.Func<Component, int, int, Texture> Picture { get; set; }
	public System.Func<int, int, string> Caption { get; set; }
	public System.Action<Component> Close { get; set; }
}
