/// <summary>
/// The host applies, restores, counts and refuses with reason codes.
/// </summary>
public static class SurfaceHostTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var prop = SurfaceFixture.Prop();
		var other = SurfaceFixture.Prop( "surface_test_other" );
		var guard = SurfaceBuildGuard.Current();
		System.Action release = null;
		try
		{
			SurfaceFixture.Reset();
			var policy = SurfaceServerHost.Policy();
			var me = Connection.Local.Id;

			var request = SurfaceFixture.Request( prop, SurfaceFixture.Red() );
			check.True( SurfaceServerHost.Apply( request ) is null, "applied" );
			var state = prop.GetComponent<SurfaceState>();
			check.True( state.IsValid() && state.Look == "{\"all\":{\"tint\":\"1,0,0\"}}", "look written" );
			check.True( request.Undo.IsValid(), "an undo object" );
			check.Equal( 1, SurfaceServerHost.Edited( Connection.Local ), "one edited prop" );
			check.Equal( null, SurfaceServerHost.Apply( SurfaceFixture.Request( prop, SurfaceFixture.Red() ) )?.Reason, "the same again is quiet" );

			policy.MaxEditedPerPlayer = 1;
			check.Equal( "surface.refuse.limit", SurfaceServerHost.Apply( SurfaceFixture.Request( other, SurfaceFixture.Red() ) )?.Reason, "limit" );
			check.True( SurfaceServerHost.Apply( SurfaceFixture.Request( prop, new SurfaceSettings { Brightness = 2f } ) ) is null, "an edited prop can change" );

			check.True( SurfaceServerHost.Reset( SurfaceFixture.Request( prop, null ) ) is null, "restored" );
			check.Equal( "", state.Look, "look cleared" );
			check.Equal( 0, SurfaceServerHost.Edited( Connection.Local ), "no longer counted" );
			check.True( state.Shown( prop.GetComponent<ModelRenderer>(), 0 ) is null, "original material" );
			policy.MaxEditedPerPlayer = 0;

			check.Equal( "surface.refuse.no_target", SurfaceServerHost.Apply( SurfaceFixture.Request( null, SurfaceFixture.Red() ) )?.Reason, "no target" );
			check.Equal( "surface.refuse.slot", SurfaceServerHost.Apply( SurfaceFixture.Request( other, SurfaceFixture.Red(), 9 ) )?.Reason, "no such slot" );

			other.Tags.Add( "player" );
			check.Equal( "surface.refuse.not_prop", SurfaceServerHost.Apply( SurfaceFixture.Request( other, SurfaceFixture.Red() ) )?.Reason, "players never" );
			other.Tags.Remove( "player" );

			policy.AllowMaterial = false;
			check.Equal( "surface.refuse.swap", SurfaceServerHost.Apply( SurfaceFixture.Request( other, new SurfaceSettings { Material = "materials/default.vmat" } ) )?.Reason, "swap refused" );

			var surfaced = SurfaceFixture.Request( other, SurfaceFixture.Red() );
			surfaced.Surface = "surfaces/nothing_here.surface";
			check.Equal( "surface.refuse.surface", SurfaceServerHost.Apply( surfaced )?.Reason, "unknown surface" );
			policy.AllowSurface = false;
			surfaced.Surface = "surfaces/metal.surface";
			check.Equal( "surface.refuse.surface", SurfaceServerHost.Apply( surfaced )?.Reason, "surface refused" );

			SurfaceBuildGuard.Install( ( Connection caller, GameObject target, bool duplicate ) => false );
			check.Equal( "surface.refuse.not_yours", SurfaceServerHost.Apply( SurfaceFixture.Request( other, SurfaceFixture.Red() ) )?.Reason, "the guard vetoes" );
			SurfaceBuildGuard.Install( guard );

			release = SurfaceGameItems.Restrict( new[] { "surface" } );
			check.Equal( "surface.refuse.unavailable", SurfaceServerHost.Apply( SurfaceFixture.Request( other, SurfaceFixture.Red() ) )?.Reason, "item restricted" );
			release();
			release = null;
			check.True( !other.GetComponent<SurfaceState>().IsValid(), "refusals write nothing" );

			SurfaceServerHost.Clear();
			policy.MaxRequestsPerSecond = 2;
			SurfaceServerHost.Apply( SurfaceFixture.Request( null, null ) );
			SurfaceServerHost.Apply( SurfaceFixture.Request( null, null ) );
			check.Equal( "surface.refuse.rate", SurfaceServerHost.Apply( SurfaceFixture.Request( other, SurfaceFixture.Red() ) )?.Reason, "rate" );
		}
		finally
		{
			release?.Invoke();
			SurfaceBuildGuard.Install( guard );
			SurfaceFixture.Reset();
			SurfaceServerHost.Policy().Reset();
			SurfaceFixture.Destroy( prop );
			SurfaceFixture.Destroy( other );
		}
		return check.Result();
	}
}
