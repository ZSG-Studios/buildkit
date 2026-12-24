/// <summary>
/// A Sign screen and a Surface (Surface) look on a Circuit build send no signals, so Circuit's checks
/// must not mistake them for an unknown signal producer: neither the inspection before a device
/// reset nor the seat graph. Meant to fail without the names a193da8 added to those two lists.
/// </summary>
public static class SignAddonsCircuitTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var rig = new BuildkitRig( 10 );
		try
		{
			SignFixture.Reset();
			SurfaceFixture.Reset();

			// Not rig.Circuit: the seat graph refuses a stock Prop, which would hide what this test is about.
			var go = new GameObject( false, "bk_sign_button" );
			go.WorldPosition = rig.Base;
			go.AddComponent<ModelRenderer>().Model = Model.Cube;
			go.AddComponent<BoxCollider>().Scale = Model.Cube.Bounds.Size;
			go.AddComponent<Rigidbody>().MotionEnabled = false;
			Ownable.Set( go, rig.Caller );
			rig.Track( new[] { go } );
			var part = CircuitCatalog.Find( "input.button" ).Create( go );
			part.CatalogId = "input.button";
			go.Enabled = true;
			var body = part.GameObject;
			var refusal = SurfaceServerHost.Apply( SurfaceFixture.Request( body, SurfaceFixture.Red() ) );
			check.True( refusal is null, "Surface changes the Circuit part's prop: " + refusal?.Reason );
			check.True( body.GetComponent<SurfaceState>().IsValid(), "the part has a look" );

			var sign = SignServerHost.Spawn( rig.Caller, SignFixture.Design( "On a build" ),
				new Transform( body.WorldPosition + Vector3.Forward * 30f ), null );
			rig.Track( new[] { sign } );

			// Under the part, to be inspected as part of the build. No weld: a joint only registers next frame.
			sign.Parent = body;
			check.True( sign.Root == body, "the screen is part of the build" );

			check.Equal( null, new CircuitNativeResetPairs().Inspect( part, rig.Caller ), "reset inspection" );

			// The graph reads the whole scene, and an effect still playing from an earlier test's tool shot isn't
			// on its passive list.
			foreach ( var effect in Game.ActiveScene.GetAllComponents<TemporaryEffect>().ToList() ) effect.GameObject.DestroyImmediate();

			var graph = new CircuitPodGraph();
			graph.Read( Game.ActiveScene );
			check.Equal( null, graph.Refusal, "seat graph" );

			// The inspection does refuse something it doesn't know, so the passes above mean something.
			sign.AddComponent<SeatSignals>( false );
			check.Equal( "unknown producer", new CircuitNativeResetPairs().Inspect( part, rig.Caller ), "a stock signal source on the build" );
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
