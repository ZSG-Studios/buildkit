//
// Host only: this file runs on the host and is never sent to clients.
// Every Surface rule and action is decided here. Startup code below plugs it into SurfaceHost.
//

SurfaceHost.Hooks().Host = new SurfaceHostAdapter();

/// <summary>
/// The host side as SurfaceHost reaches it.
/// </summary>
public sealed class SurfaceHostAdapter : SurfaceHostApi
{
	public override SurfaceRefusal Apply( SurfaceRequest request ) => SurfaceServerHost.Apply( request );

	public override SurfaceRefusal Reset( SurfaceRequest request ) => SurfaceServerHost.Reset( request );

	public override void Arrived( SurfaceState look ) => SurfaceServerHost.Arrived( look );

	public override bool Resolve( SurfaceRequest request, System.Action proceed, System.Action<SurfaceRefusal> refuse )
		=> SurfaceServerHost.Resolve( request, proceed, refuse );
}

/// <summary>
/// The host side of Surface: checks a request against the rules and the policy, then writes the look.
/// </summary>
public static class SurfaceServerHost
{
	sealed class SurfaceServerState
	{
		public readonly SurfacePolicy Policy = new();
		public readonly Dictionary<Guid, List<float>> Requests = new();
		public readonly Dictionary<string, HashSet<GameObject>> Edited = new();
		public readonly Dictionary<Guid, List<float>> Lookups = new();
	}

	static readonly SurfaceServerState state = new();

	/// <summary>Surface's limits. Change the values to set the rules for this server.</summary>
	public static SurfacePolicy Policy() => state.Policy;

	/// <summary>How many props the player has changed that still carry a look.</summary>
	public static int Edited( Connection owner )
	{
		if ( owner is null || !state.Edited.TryGetValue( owner.SteamId.ToString(), out var props ) ) return 0;
		props.RemoveWhere( prop => !prop.IsValid() || prop.IsDestroyed || Look( prop ) == "" );
		return props.Count;
	}

	/// <summary>The prop's look text, "" for none.</summary>
	public static string Look( GameObject root )
	{
		var look = root.GetComponent<SurfaceState>();
		return look.IsValid() ? look.Look ?? "" : "";
	}

	/// <summary>Forget rates and counts. For tests and a host game's reset.</summary>
	public static void Clear()
	{
		state.Requests.Clear();
		state.Edited.Clear();
		state.Lookups.Clear();
	}

	/// <summary>New material names one player may have the host look up each second.</summary>
	public const int LookupsPerSecond = 2;

	/// <summary>The most materials the host fetches for one arriving look; any more are dropped.</summary>
	public const int ArrivingFetches = 4;

	/// <summary>
	/// A material the host doesn't have is fetched here first, so only a name that really is a material
	/// is ever passed to the other players.
	/// </summary>
	public static bool Resolve( SurfaceRequest request, System.Action proceed, System.Action<SurfaceRefusal> refuse )
	{
		var caller = request?.Caller;
		var path = SurfaceText.Path( request?.Settings?.Material );
		if ( caller is null || path == "" || !state.Policy.AllowMaterial || SurfaceMaterials.Known( path ) ) return false;

		if ( !state.Lookups.TryGetValue( caller.Id, out var times ) ) state.Lookups[caller.Id] = times = new List<float>();
		if ( !SurfaceRate.TryRequest( times, Time.Now, LookupsPerSecond ) )
		{
			refuse( SurfaceRefusal.Limit( "surface.refuse.rate", LookupsPerSecond ) );
			return true;
		}

		return SurfaceMaterials.Get( path, proceed, () => refuse( SurfaceRefusal.Of( "surface.refuse.unknown" ) ) ) is null;
	}

	// The rules every request passes, in order of cost.
	static SurfaceRefusal Admit( SurfaceRequest request, out GameObject root )
	{
		root = null;
		var caller = request?.Caller;
		if ( caller is null || !SurfaceGameItems.Allows( "surface" ) ) return SurfaceRefusal.Of( "surface.refuse.unavailable" );

		var perSecond = state.Policy.MaxRequestsPerSecond;
		if ( !state.Requests.TryGetValue( caller.Id, out var times ) ) state.Requests[caller.Id] = times = new List<float>();
		if ( !SurfaceRate.TryRequest( times, Time.Now, perSecond ) ) return SurfaceRefusal.Limit( "surface.refuse.rate", perSecond );

		if ( !request.Target.IsValid() ) return SurfaceRefusal.Of( "surface.refuse.no_target" );
		root = SurfaceTargets.Root( request.Target );
		if ( root is null ) return SurfaceRefusal.Of( "surface.refuse.not_prop" );
		if ( root.IsProxy ) return SurfaceRefusal.Of( "surface.refuse.unavailable" );
		if ( !OwnableExtensions.HasAccess( root, caller ) || !SurfaceBuildGuard.Allows( caller, root, false ) )
			return SurfaceRefusal.Of( "surface.refuse.not_yours" );
		return null;
	}

	/// <summary>Apply settings to a prop. Returns null when done, or why not.</summary>
	public static SurfaceRefusal Apply( SurfaceRequest request )
	{
		var refusal = Admit( request, out var root );
		if ( refusal is not null ) return refusal;

		var policy = state.Policy;
		var settings = ( request.Settings ?? new SurfaceSettings() ).Clamp( policy.Ranges );
		if ( settings.Material != "" && !policy.AllowMaterial ) return SurfaceRefusal.Of( "surface.refuse.swap" );
		if ( settings.Material != "" && !SurfaceMaterials.Known( settings.Material ) ) return SurfaceRefusal.Of( "surface.refuse.unknown" );

		var surface = SurfaceText.Path( request.Surface );
		if ( surface != "" && !policy.AllowSurface ) return SurfaceRefusal.Of( "surface.refuse.surface" );
		if ( surface != "" && GameResource.Load<Surface>( surface ) is null ) return SurfaceRefusal.Of( "surface.refuse.surface" );

		var slot = Math.Clamp( request.Slot, -1, SurfaceDocument.MaxSlot );
		if ( slot >= 0 && !HasSlot( root, slot ) ) return SurfaceRefusal.Of( "surface.refuse.slot" );

		var before = Look( root );
		var document = SurfaceDocument.Read( before );
		document.Set( slot, settings );
		if ( surface != "" )
		{
			if ( document.Surface == "" ) document.OriginalSurface = root.GetComponentInChildren<Collider>()?.Surface?.ResourcePath ?? "";
			document.Surface = surface;
		}
		else
		{
			document.Surface = "";
			document.OriginalSurface = "";
		}

		var after = document.Write();
		if ( after == before ) return SurfaceRefusal.Quiet();

		if ( before == "" && policy.MaxEditedPerPlayer > 0 && Edited( request.Caller ) >= policy.MaxEditedPerPlayer )
			return SurfaceRefusal.Limit( "surface.refuse.limit", policy.MaxEditedPerPlayer );

		Commit( request, root, before, after );
		return null;
	}

	/// <summary>Put a prop back to its original look. Returns null when done, or why not.</summary>
	public static SurfaceRefusal Reset( SurfaceRequest request )
	{
		var refusal = Admit( request, out var root );
		if ( refusal is not null ) return refusal;

		var before = Look( root );
		if ( before == "" ) return SurfaceRefusal.Quiet();

		Commit( request, root, before, "" );
		return null;
	}

	static void Commit( SurfaceRequest request, GameObject root, string before, string after )
	{
		Write( root, after );
		request.Undo = SurfaceUndo.Create( root, before, after, request.Caller );
		Count( request.Caller, root, after );

		Log.Info( $"Surface: {request.Caller.DisplayName} {( after == "" ? "restored" : "changed" )} {root.Name} ({root.Id}) {after}" );
	}

	// Players are counted by account, so leaving and rejoining keeps the count.
	static void Count( Connection owner, GameObject root, string look )
	{
		var key = owner.SteamId.ToString();
		if ( !state.Edited.TryGetValue( key, out var props ) ) state.Edited[key] = props = new HashSet<GameObject>();
		if ( look == "" ) props.Remove( root );
		else props.Add( root );
	}

	static bool Full( Connection owner, GameObject root )
		=> state.Policy.MaxEditedPerPlayer > 0 && Look( root ) == "" && Edited( owner ) >= state.Policy.MaxEditedPerPlayer;

	/// <summary>
	/// Undo one change: put the look from before it back, if the player may still change the prop and
	/// nobody has changed it since. Returns whether it did.
	/// </summary>
	public static bool Revert( GameObject root, string before, string after, Connection caller )
	{
		if ( caller is null || !root.IsValid() || !SurfaceGameItems.Allows( "surface" ) ) return false;
		if ( Look( root ) != after ) return false;
		if ( !OwnableExtensions.HasAccess( root, caller ) || !SurfaceBuildGuard.Allows( caller, root, false ) ) return false;
		if ( before != "" && Full( caller, root ) ) return false;

		Write( root, before );
		Count( caller, root, before );
		Log.Info( $"Surface: {caller.DisplayName} undid a change to {root.Name} ({root.Id})" );
		return true;
	}

	/// <summary>
	/// A look that came with a prop instead of through a request: held to the same rules, against the
	/// prop's owner, and rewritten as the host would have written it. What isn't allowed is removed.
	/// </summary>
	public static void Arrived( SurfaceState arriving )
	{
		if ( !arriving.IsValid() || arriving.Admitted ) return;
		arriving.Admitted = true;

		var text = arriving.Look ?? "";
		if ( text == "" ) return;

		var root = arriving.GameObject;
		var owner = root.GetComponent<Ownable>()?.Owner;
		var document = SurfaceDocument.Read( text );
		var policy = state.Policy;

		var refused = !SurfaceGameItems.Allows( "surface" ) || SurfaceTargets.Root( root ) != root
			|| ( owner is not null && ( !SurfaceBuildGuard.Allows( owner, root, false )
				|| ( policy.MaxEditedPerPlayer > 0 && Edited( owner ) >= policy.MaxEditedPerPlayer ) ) );

		// A paste carries the colliders as they were, surface included.
		var original = Loadable( document.OriginalSurface );
		if ( document.Surface != "" && ( refused || !policy.AllowSurface || Loadable( document.Surface ) == "" ) )
		{
			foreach ( var collider in root.GetComponentsInChildren<Collider>() )
				collider.Surface = original == "" ? null : GameResource.Load<Surface>( original );
			document.Surface = "";
		}
		document.OriginalSurface = document.Surface == "" ? "" : original;

		document.All = Allowed( document.All );
		foreach ( var slot in document.Slots.Keys.ToList() ) document.Slots[slot] = Allowed( document.Slots[slot] );

		if ( refused ) arriving.Look = "";
		else Admit( arriving, document, owner );
		if ( owner is not null && arriving.Look != "" ) Count( owner, root, arriving.Look );
		if ( refused ) Log.Info( $"Surface: removed an arriving look from {root.Name} ({root.Id})" );
	}

	// Write an arriving look. Materials the host doesn't have are held back until it has fetched them.
	static void Admit( SurfaceState arriving, SurfaceDocument document, Connection owner )
	{
		var all = new List<SurfaceSettings> { document.All };
		all.AddRange( document.Slots.Values );
		var missing = all.Select( x => x.Material ).Where( x => x != "" && !SurfaceMaterials.Known( x ) ).Distinct().ToList();

		foreach ( var settings in all )
			if ( missing.IndexOf( settings.Material ) >= ArrivingFetches ) settings.Material = "";
		var full = document.Write();

		foreach ( var settings in all )
			if ( missing.Contains( settings.Material ) ) settings.Material = "";
		var held = document.Write();
		arriving.Look = held;

		var root = arriving.GameObject;
		var wanted = missing.Take( ArrivingFetches ).ToList();
		foreach ( var path in wanted )
			SurfaceMaterials.Get( path, () =>
			{
				// Only if nobody has touched it since.
				if ( !arriving.IsValid() || arriving.Look != held || !wanted.All( x => SurfaceMaterials.Known( x ) ) ) return;
				Write( root, full );
				if ( owner is not null ) Count( owner, root, full );
			} );
	}

	static SurfaceSettings Allowed( SurfaceSettings settings )
	{
		var clamped = settings.Clamp( state.Policy.Ranges );
		if ( !state.Policy.AllowMaterial ) clamped.Material = "";
		return clamped;
	}

	static string Loadable( string surface ) => surface != "" && GameResource.Load<Surface>( surface ) is not null ? surface : "";

	/// <summary>Set the synced look of a prop, adding the component on first use.</summary>
	public static void Write( GameObject root, string look )
	{
		var component = root.GetComponent<SurfaceState>();
		var added = !component.IsValid();
		if ( added )
		{
			if ( look == "" ) return;
			component = root.AddComponent<SurfaceState>();
		}

		component.Admitted = true;
		component.Preview = null;
		component.Look = look;
		// A new component reaches the other players only with a refresh of the object.
		if ( added ) root.Network?.Refresh();
		component.Refresh();
	}

	static bool HasSlot( GameObject root, int slot )
	{
		foreach ( var renderer in SurfaceTargets.Renderers( root ) )
			if ( renderer.Model.IsValid() && slot < renderer.Model.Materials.Length ) return true;
		return false;
	}
}
