/// <summary>
/// A document goes onto a prop's slots and surface, and comes off again.
/// </summary>
public static class SurfaceApplierTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var prop = SurfaceFixture.Prop();
		var applier = new SurfaceApplier();
		var start = SurfaceCache.Count();
		try
		{
			var renderer = prop.GetComponent<ModelRenderer>();
			var collider = prop.GetComponent<BoxCollider>();
			var document = new SurfaceDocument { Surface = "surfaces/metal.surface" };
			document.Set( -1, SurfaceFixture.Red() );

			applier.Show( prop, document.Write() );
			check.Equal( renderer.Model.Materials.Length, applier.Count, "every slot" );
			check.True( SurfaceCache.Owns( applier.Shown( renderer, 0 ) ), "the slot wears a copy" );
			check.True( collider.Surface is not null && collider.Surface.ResourcePath == "surfaces/metal.surface", "surface set" );

			// Switching the renderer off and on makes a new scene object; the look goes onto it.
			renderer.Enabled = false;
			renderer.Enabled = true;
			applier.Show( prop, document.Write() );
			check.Equal( start + 1, SurfaceCache.Count(), "still the one copy" );

			applier.Show( prop, "" );
			check.Equal( 0, applier.Count, "nothing left" );
			check.True( collider.Surface is null, "surface restored" );
			check.Equal( start, SurfaceCache.Count(), "copies released" );

			// A material swap with nothing else needs no copy.
			var swap = new SurfaceDocument();
			swap.Set( 0, new SurfaceSettings { Material = "materials/default.vmat" } );
			applier.Show( prop, swap.Write() );
			check.Equal( "materials/default.vmat", applier.Shown( renderer, 0 )?.ResourcePath, "swapped" );
			check.Equal( start, SurfaceCache.Count(), "no copy" );
		}
		finally
		{
			applier.Restore();
			SurfaceFixture.Destroy( prop );
		}
		return check.Result();
	}
}
