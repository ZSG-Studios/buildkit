/// <summary>
/// Loads a material by local path or cloud ident on this machine.
/// </summary>
public static class SurfaceMaterials
{
	sealed class SurfaceWait
	{
		public readonly List<System.Action> Ready = new();
		public readonly List<System.Action> Failed = new();
	}

	sealed class SurfaceLoads
	{
		public readonly Dictionary<string, Material> Loaded = new();
		public readonly Dictionary<string, SurfaceWait> Waiting = new();
	}

	static readonly SurfaceLoads state = new();

	/// <summary>Whether <paramref name="path"/> names a material this machine already has.</summary>
	public static bool Known( string path )
	{
		if ( state.Loaded.ContainsKey( path ) ) return true;

		// Loading a missing file hands back the error material, not null, so ask the file system first.
		if ( !FileSystem.Mounted.FileExists( path + "_c" ) && !FileSystem.Mounted.FileExists( path ) ) return false;

		var local = Material.Load( path );
		if ( local is null ) return false;

		state.Loaded[path] = local;
		return true;
	}

	/// <summary>
	/// The material, when it is at hand. Otherwise null and the package is fetched:
	/// <paramref name="ready"/> is called if it arrives, <paramref name="failed"/> if it can't.
	/// </summary>
	public static Material Get( string path, System.Action ready, System.Action failed = null )
	{
		if ( Known( path ) ) return state.Loaded[path];

		var fetching = state.Waiting.TryGetValue( path, out var waiting );
		if ( !fetching ) state.Waiting[path] = waiting = new SurfaceWait();
		if ( ready is not null ) waiting.Ready.Add( ready );
		if ( failed is not null ) waiting.Failed.Add( failed );
		if ( !fetching ) _ = Fetch( path );
		return null;
	}

	static async System.Threading.Tasks.Task Fetch( string path )
	{
		// Scripts can't await inside a try; the engine answers null when it can't load the package.
		// A file path that isn't here is not a package name: nothing to ask for.
		var material = path.EndsWith( ".vmat" ) ? null : await Cloud.Load<Material>( path );

		var waiting = state.Waiting[path];
		state.Waiting.Remove( path );
		if ( material is not null ) state.Loaded[path] = material;
		foreach ( var call in material is null ? waiting.Failed : waiting.Ready ) call();
	}
}
