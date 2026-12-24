/// <summary>
/// A duplicated or blueprinted prop (both go through the object's JSON) keeps its look, and
/// restoring the copy gives the model's own material.
/// </summary>
public static class SurfaceDuplicateTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var prop = SurfaceFixture.Prop();
		GameObject copy = null;
		try
		{
			SurfaceFixture.Reset();
			SurfaceServerHost.Apply( SurfaceFixture.Request( prop, SurfaceFixture.Red() ) );
			var look = SurfaceServerHost.Look( prop );

			var dupe = DuplicationData.CreateFromObjects( new[] { prop }, new Transform( SurfaceFixture.Origin ) );
			var json = dupe.Objects[0].DeepClone().AsObject();
			check.True( json.ToJsonString().Contains( "SurfaceState" ), "the component is in the dupe" );

			// The copy keeps the ids, so the original goes first.
			prop.DestroyImmediate();

			copy = new GameObject( false );
			copy.Deserialize( json );
			copy.Enabled = true;

			var state = copy.GetComponent<SurfaceState>();
			check.True( state.IsValid(), "the copy has the component" );
			check.Equal( look, state?.Look, "the look is kept" );
			state.Refresh();
			var renderer = copy.GetComponent<ModelRenderer>();
			check.True( SurfaceCache.Owns( state.Shown( renderer, 0 ) ), "the copy wears it" );

			SurfaceServerHost.Reset( SurfaceFixture.Request( copy, null ) );
			check.True( state.Shown( renderer, 0 ) is null, "restoring the copy gives the original" );
		}
		finally
		{
			SurfaceServerHost.Policy().Reset();
			SurfaceFixture.Destroy( prop );
			SurfaceFixture.Destroy( copy );
		}
		return check.Result();
	}
}
