/// <summary>
/// A Sign screen welded to a prop that Surface (Surface) changed, copied from the prop with Blueprint
/// and pasted: the screen comes along with its design, welded to the pasted prop, and the pasted prop
/// wears the look. The originals are left alone.
/// </summary>
public static class SignAddonsBlueprintTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var rig = new BuildkitRig( 8 );
		try
		{
			SignFixture.Reset();
			SurfaceFixture.Reset();

			var prop = rig.Prop( Vector3.Zero, "bk_sign_prop" );
			var refusal = SurfaceServerHost.Apply( SurfaceFixture.Request( prop, SurfaceFixture.Red() ) );
			check.True( refusal is null, "Surface changes the prop: " + refusal?.Reason );
			var look = SurfaceServerHost.Look( prop );

			var sign = SignServerHost.Spawn( rig.Caller, SignFixture.Design( "Garage" ),
				new Transform( prop.WorldPosition + Vector3.Forward * 30f ), prop );
			rig.Track( new[] { sign } );
			var design = sign.GetComponent<SignScreen>().Design;

			check.True( rig.Copy( prop ) is not null, "Blueprint copies the prop: " + rig.LastReason );
			check.Equal( 2, rig.LastCount, "the prop and the welded screen" );

			var roots = rig.Paste( new Vector3( 0f, 0f, 500f ) );
			check.Equal( 2, roots.Count, "the paste brings both: " + rig.LastReason );
			var pastedSign = roots.FirstOrDefault( x => x.GetComponent<SignScreen>().IsValid() );
			var pastedProp = roots.FirstOrDefault( x => x.GetComponent<Prop>().IsValid() );
			check.True( pastedSign.IsValid() && pastedSign != sign, "a new screen" );
			check.True( pastedProp.IsValid() && pastedProp != prop, "a new prop" );
			if ( !pastedSign.IsValid() || !pastedProp.IsValid() ) return check.Result();

			check.Equal( design, pastedSign.GetComponent<SignScreen>().Design, "the screen's design" );
			var weld = pastedSign.GetComponentInChildren<FixedJoint>( true );
			check.True( weld.IsValid() && weld.Body == pastedProp, "the screen is welded to the pasted prop" );

			var state = pastedProp.GetComponent<SurfaceState>();
			check.True( state.IsValid(), "the pasted prop has a Surface look" );
			if ( state.IsValid() )
			{
				check.Equal( look, state.Look, "the look" );
				state.Refresh();
				check.True( SurfaceCache.Owns( state.Shown( pastedProp.GetComponent<ModelRenderer>(), 0 ) ), "the pasted prop wears it" );
			}

			check.Equal( look, SurfaceServerHost.Look( prop ), "the original keeps its look" );
			check.True( sign.GetComponentInChildren<FixedJoint>( true )?.Body == prop, "the original screen stays on the original prop" );
		}
		finally
		{
			rig.Clean();
			SignFixture.Reset();
			SurfaceServerHost.Policy().Reset();
			SurfaceServerHost.Clear();
		}
		return check.Result();
	}
}
