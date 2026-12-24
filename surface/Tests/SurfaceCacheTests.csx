/// <summary>
/// Identical settings on one material share a copy; the copy goes when its last user lets go.
/// </summary>
public static class SurfaceCacheTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var source = Model.Cube.Materials[0];
		var start = SurfaceCache.Count();

		var a = SurfaceCache.Take( source, SurfaceFixture.Red() );
		var b = SurfaceCache.Take( source, SurfaceFixture.Red() );
		var c = SurfaceCache.Take( source, new SurfaceSettings { Brightness = 2f } );
		check.True( a is not null && a != source, "a copy, not the source" );
		check.True( a == b, "identical settings share" );
		check.True( a != c, "different settings don't" );
		check.Equal( 2, SurfaceCache.Users( a ), "two users" );
		check.Equal( start + 2, SurfaceCache.Count(), "two copies" );

		SurfaceCache.Give( a );
		check.True( SurfaceCache.Owns( a ), "kept while used" );
		SurfaceCache.Give( b );
		check.True( !SurfaceCache.Owns( a ), "released by the last user" );
		SurfaceCache.Give( b );
		SurfaceCache.Give( source );
		SurfaceCache.Give( c );
		check.Equal( start, SurfaceCache.Count(), "all released" );
		return check.Result();
	}
}
