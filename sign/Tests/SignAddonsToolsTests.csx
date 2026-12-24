/// <summary>
/// Sign and Surface (Surface) next to the other building tools: Align moves a screen and a changed
/// prop without losing their state, and neither Stack nor Surface treats a screen as a prop.
/// </summary>
public static class SignAddonsToolsTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var rig = new BuildkitRig( 9 );
		try
		{
			SignFixture.Reset();
			SurfaceFixture.Reset();

			var prop = rig.Prop( Vector3.Zero, "bk_sign_align" );
			var refusal = SurfaceServerHost.Apply( SurfaceFixture.Request( prop, SurfaceFixture.Red() ) );
			check.True( refusal is null, "Surface changes the prop: " + refusal?.Reason );
			var look = SurfaceServerHost.Look( prop );

			var sign = SignServerHost.Spawn( rig.Caller, SignFixture.Design( "Moved" ),
				new Transform( prop.WorldPosition + Vector3.Left * 120f ), null );
			rig.Track( new[] { sign } );
			var design = sign.GetComponent<SignScreen>().Design;

			AlignMove( check, rig, sign, "Align moves a screen" );
			check.Equal( design, sign.GetComponent<SignScreen>().Design, "the moved screen keeps its design" );

			AlignMove( check, rig, prop, "Align moves a changed prop" );
			check.Equal( look, SurfaceServerHost.Look( prop ), "the moved prop keeps its look" );

			check.True( StackSource.Find( sign ) is null, "Stack doesn't take a screen for a prop" );
			check.True( StackSource.Find( prop ) == prop, "Stack still takes the changed prop" );

			var painted = SurfaceServerHost.Apply( SurfaceFixture.Request( sign, SurfaceFixture.Red() ) );
			check.Equal( "surface.refuse.not_prop", painted?.Reason, "Surface refuses a screen" );
			check.Equal( "", SurfaceServerHost.Look( sign ), "and leaves it unchanged" );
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

	// Point-to-point through Align's host hook, as the tool asks for it.
	static void AlignMove( SignCheck check, BuildkitRig rig, GameObject target, string label )
	{
		var from = target.WorldPosition;
		var offset = new Vector3( 0f, 0f, 90f );
		var set = new AlignConstructSet();
		set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, target, from, Vector3.Zero ) );
		AlignTestScene.Add( set, AlignConstructKind.Point, from + offset, Vector3.Zero );

		var result = AlignHost.Hooks().Act( rig.Caller, new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = target, Constructs = set } );
		check.Equal( null, result.Reason, label );
		check.Near( from + offset, target.WorldPosition, 0.1f, label + " to the point" );
	}
}
