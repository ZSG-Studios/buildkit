/// <summary>
/// Loads a material by local path or cloud ident on this machine. A terrain layer's path (.tmat) gives
/// a material made here from that layer's pictures, on every machine that has the terrain.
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
		if ( path.EndsWith( ".tmat" ) ) return Ground( path );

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

	// A terrain layer is pictures, not a material: put them on a copy of the plain material. Scripts
	// can't load a layer by path, so it is found on the scene's terrain.
	static bool Ground( string path )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return false;
		foreach ( var terrain in scene.GetAllComponents<Terrain>() )
		{
			foreach ( var layer in terrain.Storage?.Materials ?? new() )
			{
				if ( layer is null || layer.ResourcePath != path ) continue;
				var material = Material.Load( "materials/default.vmat" )?.CreateCopy();
				if ( material is null ) return false;
				// Every value before the material is first drawn. A dedicated server has no textures: it
				// draws nothing, and only has to accept the path and pass it on.
				if ( (layer.BCRTexture ?? Texture.Load( layer.AlbedoImage )) is { } colour ) material.Set( "g_tColor", colour );
				if ( Texture.Load( layer.NormalImage ) is { } normal ) material.Set( "g_tNormal", normal );
				state.Loaded[path] = material;
				return true;
			}
		}
		return false;
	}

	static async System.Threading.Tasks.Task Fetch( string path )
	{
		// Scripts can't await inside a try; the engine answers null when it can't load the package.
		// A file path that isn't here is not a package name: nothing to ask for.
		var material = path.EndsWith( ".vmat" ) || path.EndsWith( ".tmat" ) ? null : await Cloud.Load<Material>( path );

		var waiting = state.Waiting[path];
		state.Waiting.Remove( path );
		if ( material is not null ) state.Loaded[path] = material;
		foreach ( var call in material is null ? waiting.Failed : waiting.Ready ) call();
	}
}
