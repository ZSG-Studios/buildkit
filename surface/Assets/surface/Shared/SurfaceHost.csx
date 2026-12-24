/// <summary>
/// What the host does for Surface. Server/SurfaceServerHost.server.csx overrides these. A class rather
/// than stored delegates: a script reload drops a delegate that names a script type.
/// </summary>
public class SurfaceHostApi
{
	/// <summary>Set the settings on a prop's slot (-1: all) and surface. Null, or why not.</summary>
	public virtual SurfaceRefusal Apply( SurfaceRequest request ) => SurfaceRefusal.Of( "surface.refuse.unavailable" );

	/// <summary>Put a prop back to its original look. Null, or why not.</summary>
	public virtual SurfaceRefusal Reset( SurfaceRequest request ) => SurfaceRefusal.Of( "surface.refuse.unavailable" );

	/// <summary>
	/// Before applying: fetch a material the host doesn't have. True when it took the request over, and
	/// will call the first action once the material is here or the second with why not.
	/// </summary>
	public virtual bool Resolve( SurfaceRequest request, System.Action proceed, System.Action<SurfaceRefusal> refuse ) => false;

	/// <summary>Check a look that arrived with a prop (paste, save or blueprint) before it is drawn.</summary>
	public virtual void Arrived( SurfaceState look ) { }
}

/// <summary>
/// The host side as shared code calls it. Without a host, requests are refused.
/// </summary>
public sealed class SurfaceHostHooks
{
	/// <summary>Null on a client.</summary>
	public SurfaceHostApi Host { get; set; }

	public SurfaceRefusal Apply( SurfaceRequest request ) =>
		Host is null ? SurfaceRefusal.Of( "surface.refuse.unavailable" ) : Host.Apply( request );

	public SurfaceRefusal Reset( SurfaceRequest request ) =>
		Host is null ? SurfaceRefusal.Of( "surface.refuse.unavailable" ) : Host.Reset( request );

	public bool Resolve( SurfaceRequest request, System.Action proceed, System.Action<SurfaceRefusal> refuse ) =>
		Host is not null && Host.Resolve( request, proceed, refuse );

	public void Arrived( SurfaceState look ) => Host?.Arrived( look );
}

/// <summary>
/// Where shared code reaches the host side of Surface.
/// </summary>
public static class SurfaceHost
{
	static readonly SurfaceHostHooks hooks = new();

	public static SurfaceHostHooks Hooks() => hooks;
}

/// <summary>
/// One request from a player. The host checks and clamps everything in it.
/// </summary>
public sealed class SurfaceRequest
{
	public Connection Caller { get; set; }
	public GameObject Target { get; set; }
	public int Slot { get; set; } = -1;
	public SurfaceSettings Settings { get; set; } = new();
	public string Surface { get; set; } = "";

	/// <summary>Set by the host on success: the undo entry's object.</summary>
	public GameObject Undo { get; set; }
}
