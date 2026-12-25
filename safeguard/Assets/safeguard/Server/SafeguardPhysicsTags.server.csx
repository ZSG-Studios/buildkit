/// <summary>Host tag access uses the same configuration as the predicted collision rules.</summary>
public static class SafeguardPhysicsTags
{
	public static bool IsPlayer( GameObject root ) => root.Tags.Has( "player" ) || root.Tags.Has( SafeguardGhostSettings.Current().Player );
	public static string GhostTag() => SafeguardGhostSettings.Current().Ghost;
	public static string PickupTag() => SafeguardGhostSettings.Current().Pickup;
	public static string FixtureTag() => SafeguardGhostSettings.Current().Fixture;
	public static string VehicleGhostTag() => SafeguardGhostSettings.Current().FixturePass;
	public static void SetTag( GameObject go, string tag, bool on )
	{
		if ( go.Tags.Has( tag, false ) == on ) return;
		if ( on ) go.Tags.Add( tag );
		else go.Tags.Remove( tag );
		Resend( go );
	}

	// A guest gets an object's tags only with its spawn or a refresh. A few roots go each frame,
	// each once however often it changed, so a full world doesn't go out in one.
	static readonly Queue<GameObject> changed = new();
	static readonly HashSet<GameObject> waiting = new();

	public static void Resend( GameObject go )
	{
		if ( !Networking.IsHost || !go.IsValid() ) return;
		var root = go.Root;
		// A player's object belongs to their own machine; a refresh from here would overwrite it.
		if ( root.Network.Active && !IsPlayer( root ) && waiting.Add( root ) ) changed.Enqueue( root );
	}

	public static void Flush()
	{
		for ( var sent = 0; sent < 8 && changed.Count > 0; sent++ )
		{
			var root = changed.Dequeue();
			waiting.Remove( root );
			if ( root.IsValid() && !root.IsDestroyed && root.Network.Active ) root.Network.Refresh();
		}
	}
}
