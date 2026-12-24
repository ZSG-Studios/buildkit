/// <summary>
/// The preview shows on this machine without changing the prop's synced look, and goes away again.
/// </summary>
public static class SurfaceAimTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var prop = SurfaceFixture.Prop();
		var aim = new SurfaceAim();
		var start = SurfaceCache.Count();
		try
		{
			SurfaceFixture.Reset();

			aim.Show( prop, -1, SurfaceFixture.Red() );
			check.Equal( start + 1, SurfaceCache.Count(), "previewed" );
			check.True( !prop.GetComponent<SurfaceState>().IsValid(), "nothing added to the prop" );
			aim.Clear();
			check.Equal( start, SurfaceCache.Count(), "preview removed" );

			SurfaceServerHost.Apply( SurfaceFixture.Request( prop, SurfaceFixture.Red() ) );
			var state = prop.GetComponent<SurfaceState>();
			var renderer = prop.GetComponent<ModelRenderer>();
			var applied = state.Shown( renderer, 0 );
			aim.Show( prop, -1, new SurfaceSettings { Brightness = 2f } );
			check.True( state.Shown( renderer, 0 ) != applied, "previewed over a look" );
			check.Equal( "{\"all\":{\"tint\":\"1,0,0\"}}", state.Look, "the look is unchanged" );
			aim.Clear();
			check.True( state.Preview is null, "preview cleared" );
			check.True( SurfaceCache.Owns( state.Shown( renderer, 0 ) ), "the look is back" );
		}
		finally
		{
			aim.Clear();
			SurfaceServerHost.Policy().Reset();
			SurfaceFixture.Destroy( prop );
		}
		return check.Result();
	}
}
