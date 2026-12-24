/// <summary>
/// A Surface look travels with a copy, and the pasted one is held to the host's rules: values out of
/// range arrive clamped, and a forbidden material or surface is dropped.
/// </summary>
public static class BlueprintSurfacePasteTests
{
	const string Wild = "{\"all\":{\"opacity\":\"-5\",\"glow\":\"1e38\",\"scale\":\"9999,1\"}}";
	const string Swapped = "{\"all\":{\"material\":\"materials/default.vmat\",\"tint\":\"1,0,0\"},\"surface\":\"surfaces/metal.surface\"}";

	public static string Run()
	{
		var check = new BlueprintCheck();
		var rig = new BuildkitRig( -10 );
		try
		{
			SurfaceServerHost.Policy().Reset();

			var arrived = Paste( check, rig, "bp_look_wild", Wild, 0f );
			if ( arrived.IsValid() )
			{
				var settings = SurfaceDocument.Read( arrived.Look ).All;
				check.Equal( SurfaceServerHost.Policy().Ranges.MinOpacity, settings.Opacity, "opacity held" );
				check.Equal( SurfaceServerHost.Policy().Ranges.MaxGlow, settings.Glow, "glow held" );
				check.Equal( SurfaceServerHost.Policy().Ranges.MaxScale, settings.Scale.x, "scale held" );
			}

			SurfaceServerHost.Policy().AllowMaterial = false;
			SurfaceServerHost.Policy().AllowSurface = false;
			arrived = Paste( check, rig, "bp_look_swapped", Swapped, 96f );
			if ( arrived.IsValid() ) check.Equal( "{\"all\":{\"tint\":\"1,0,0\"}}", arrived.Look, "forbidden material and surface dropped" );
		}
		finally
		{
			SurfaceServerHost.Policy().Reset();
			rig.Clean();
		}
		return check.Result();
	}

	// Copies a prop whose look was never checked here (as a hostile save would hold it) and pastes it.
	static SurfaceState Paste( BlueprintCheck check, BuildkitRig rig, string name, string look, float side )
	{
		var source = rig.Prop( Vector3.Right * side, name );
		var state = source.AddComponent<SurfaceState>();
		state.Admitted = true;
		state.Look = look;

		var text = rig.Copy( source );
		check.True( text is not null, name + " copy: " + rig.LastReason );
		if ( text is null ) return null;

		var roots = rig.Paste( new Vector3( 0f, side, 300f ) );
		var pasted = roots.Count == 1 ? roots[0].GetComponent<SurfaceState>() : null;
		check.True( pasted.IsValid() && pasted != state, name + " pasted with its look: " + rig.LastReason );
		if ( pasted.IsValid() ) pasted.Refresh();
		return pasted;
	}
}
