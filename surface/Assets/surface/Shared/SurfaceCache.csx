/// <summary>
/// This machine's material copies. Identical settings on the same material share one copy, which is
/// released when its last user lets go.
/// </summary>
public static class SurfaceCache
{
	sealed class SurfaceCacheState
	{
		public readonly Dictionary<string, SurfaceCopy> Copies = new();
		public readonly Dictionary<Material, SurfaceCopy> ByCopy = new();
		public readonly Dictionary<Material, int> Ids = new();
		public int NextId;
	}

	static readonly SurfaceCacheState state = new();

	/// <summary>How many copies are alive.</summary>
	public static int Count() => state.Copies.Count;

	/// <summary>A small number for a material, the same for as long as the scripts are loaded.</summary>
	public static int Id( Material material )
	{
		if ( !state.Ids.TryGetValue( material, out var id ) ) state.Ids[material] = id = ++state.NextId;
		return id;
	}

	/// <summary>Whether <paramref name="material"/> is a copy made here.</summary>
	public static bool Owns( Material material ) => material is not null && state.ByCopy.ContainsKey( material );

	/// <summary>A copy of <paramref name="source"/> with <paramref name="settings"/>, one more user on it.</summary>
	public static Material Take( Material source, SurfaceSettings settings )
	{
		if ( source is null ) return null;
		var id = Id( source );

		// The material swap is already in the source, so it isn't part of the key.
		var node = settings.ToNode();
		node.Remove( "material" );
		var key = id + node.ToJsonString();

		if ( !state.Copies.TryGetValue( key, out var copy ) )
		{
			var material = source.CreateCopy();
			if ( material is null ) return null;
			// Set every value before the copy is first drawn: a drawn copy doesn't pick up later ones.
			SurfaceShader.Apply( material, settings );
			copy = new SurfaceCopy { Key = key, Material = material };
			state.Copies[key] = copy;
			state.ByCopy[material] = copy;
		}

		copy.Users++;
		return copy.Material;
	}

	/// <summary>One user fewer on a copy from <see cref="Take"/>. Other materials are ignored.</summary>
	public static void Give( Material material )
	{
		if ( material is null || !state.ByCopy.TryGetValue( material, out var copy ) ) return;
		if ( --copy.Users > 0 ) return;

		state.ByCopy.Remove( material );
		state.Copies.Remove( copy.Key );
		material.ReleaseCopy();
	}

	/// <summary>The users of a copy, 0 for one not held.</summary>
	public static int Users( Material material ) => material is not null && state.ByCopy.TryGetValue( material, out var copy ) ? copy.Users : 0;
}

public sealed class SurfaceCopy
{
	public string Key { get; set; }
	public Material Material { get; set; }
	public int Users { get; set; }
}
