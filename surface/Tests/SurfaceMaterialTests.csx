/// <summary>
/// Only a name the host can load as a material reaches the other players, whether it is applied with the
/// tool or arrives with a pasted prop.
/// </summary>
public static class SurfaceMaterialTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var prop = SurfaceFixture.Prop();
		var pasted = SurfaceFixture.Prop();
		try
		{
			SurfaceFixture.Reset();
			const string unknown = "materials/buildkit_no_such_material.vmat";

			var request = SurfaceFixture.Request( prop, new SurfaceSettings { Material = unknown } );
			check.Equal( "surface.refuse.unknown", SurfaceServerHost.Apply( request )?.Reason, "an unknown name is refused" );
			check.Equal( "", SurfaceServerHost.Look( prop ), "and never written" );

			request = SurfaceFixture.Request( prop, new SurfaceSettings { Material = "materials/default.vmat" } );
			check.True( !SurfaceServerHost.Resolve( request, () => { }, _ => { } ), "a material the host has needs no fetch" );
			check.True( SurfaceServerHost.Apply( request ) is null, "and applies" );

			var state = pasted.AddComponent<SurfaceState>();
			state.Look = "{\"all\":{\"material\":\"" + unknown + "\",\"tint\":\"1,0,0\"}}";
			state.Refresh();
			check.Equal( "{\"all\":{\"tint\":\"1,0,0\"}}", state.Look, "a pasted unknown name is held back" );
		}
		finally
		{
			SurfaceServerHost.Policy().Reset();
			SurfaceFixture.Destroy( prop );
			SurfaceFixture.Destroy( pasted );
		}
		// A terrain layer is only known while a terrain in the scene has it.
		check.True( !SurfaceMaterials.Known( "materials/no_such_layer.tmat" ), "a layer no terrain has is unknown" );
		return check.Result();
	}
}
