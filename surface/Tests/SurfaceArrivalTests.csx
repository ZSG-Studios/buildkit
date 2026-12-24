/// <summary>
/// A look that arrives with a prop (paste, save, blueprint) is held to the host's rules before it is
/// drawn, and unreadable or out-of-range text never reaches a material.
/// </summary>
public static class SurfaceArrivalTests
{
	public static string Run()
	{
		var check = new SurfaceCheck();
		var wild = SurfaceFixture.Prop();
		var swapped = SurfaceFixture.Prop();
		var hidden = SurfaceFixture.Prop();
		try
		{
			SurfaceFixture.Reset();

			var arrived = Arrive( wild, "{\"all\":{\"opacity\":\"-5\",\"glow\":\"1e38\",\"scale\":\"9999,1\"}}" );
			var settings = SurfaceDocument.Read( arrived.Look ).All;
			check.Equal( SurfaceServerHost.Policy().Ranges.MinOpacity, settings.Opacity, "opacity held" );
			check.Equal( SurfaceServerHost.Policy().Ranges.MaxGlow, settings.Glow, "glow held" );
			check.Equal( SurfaceServerHost.Policy().Ranges.MaxScale, settings.Scale.x, "scale held" );
			check.True( !arrived.Look.Contains( "1E+38" ) && !arrived.Look.Contains( "-5" ), "rewritten as the host writes it" );

			SurfaceServerHost.Policy().AllowMaterial = false;
			SurfaceServerHost.Policy().AllowSurface = false;
			arrived = Arrive( swapped, "{\"all\":{\"material\":\"materials/default.vmat\",\"tint\":\"1,0,0\"},\"surface\":\"surfaces/metal.surface\"}" );
			check.Equal( "{\"all\":{\"tint\":\"1,0,0\"}}", arrived.Look, "forbidden material and surface dropped" );
			check.True( swapped.GetComponent<BoxCollider>().Surface is null, "collider surface put back" );

			check.Equal( "", Arrive( hidden, "{\"all\":{},\"all\":{}}" ).Look, "duplicate keys are no look" );
			check.Equal( "", SurfaceDocument.Read( new string( ' ', SurfaceDocument.MaxLook + 1 ) ).Write(), "overlong text is no look" );
			check.Equal( 16f, SurfaceDocument.Read( "{\"all\":{\"brightness\":\"500\"}}" ).All.Brightness, "a client never draws past the hard range" );
		}
		finally
		{
			SurfaceServerHost.Policy().Reset();
			SurfaceFixture.Destroy( wild );
			SurfaceFixture.Destroy( swapped );
			SurfaceFixture.Destroy( hidden );
		}
		return check.Result();
	}

	// What a paste does: the component is there with its saved text, and the next refresh is the first.
	static SurfaceState Arrive( GameObject prop, string look )
	{
		var state = prop.AddComponent<SurfaceState>();
		state.Look = look;
		state.Refresh();
		return state;
	}
}
