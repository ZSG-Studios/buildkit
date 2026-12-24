/// <summary>
/// Test helpers: a prop to restyle and a clean host. Test-only, never published.
/// </summary>
public static class SurfaceFixture
{
	public static readonly Vector3 Origin = new Vector3( 0, 0, 8000 );

	/// <summary>A cube prop with a renderer and a box collider, not networked.</summary>
	public static GameObject Prop( string name = "surface_test_prop" )
	{
		var go = new GameObject( false, name );
		go.WorldPosition = Origin;

		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = Model.Cube;
		var collider = go.AddComponent<BoxCollider>();
		collider.Scale = Model.Cube.Bounds.Size;

		go.Enabled = true;
		return go;
	}

	public static SurfaceRequest Request( GameObject target, SurfaceSettings settings, int slot = -1 )
		=> new SurfaceRequest { Caller = Connection.Local, Target = target, Slot = slot, Settings = settings };

	public static SurfaceSettings Red() => new SurfaceSettings { Tint = new Color( 1, 0, 0 ) };

	/// <summary>Default policy and forgotten rates, with no request limit unless the test sets one.</summary>
	public static void Reset()
	{
		SurfaceServerHost.Policy().Reset();
		SurfaceServerHost.Policy().MaxRequestsPerSecond = 0;
		SurfaceServerHost.Clear();
	}

	public static void Destroy( GameObject go )
	{
		if ( !go.IsValid() ) return;
		go.GetComponent<SurfaceState>()?.Destroy();
		go.DestroyImmediate();
	}
}
