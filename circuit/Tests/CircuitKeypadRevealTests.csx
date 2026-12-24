/// <summary>Drive the authored keypad face through construction and its next update without moving the camera.</summary>
public static class CircuitKeypadRevealTests
{
	const string FaceName = "circuit_keypad_face";

	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene?.Camera;
		if ( !camera.IsValid() ) return "keypad reveal requires the test scene camera";
		var existing = Faces( scene );
		if ( existing.Count != 0 ) return "keypad reveal requires a scene without active keypad faces";
		var rig = new CircuitTestRig();
		CircuitKeypad pad = null;
		try
		{
			var look = CircuitLooks.Find( "input.keypad" );
			var model = look?.Model();
			if ( model is null || model.IsError || model.Name != "circuit/field/keypad.vmdl" )
				return "keypad reveal requires the authored housing";
			var mount = new Transform( camera.WorldPosition + camera.WorldRotation.Forward * 36f,
				Rotation.LookAt( -camera.WorldRotation.Forward, camera.WorldRotation.Up ) );
			var body = rig.Object( "circuit_test_keypad_reveal" );
			body.WorldTransform = CircuitField.Place( mount, look );
			var renderer = body.AddComponent<ModelRenderer>();
			renderer.Model = model;
			CircuitField.Fit( look, renderer, body.AddComponent<BoxCollider>() );
			pad = body.AddComponent<CircuitKeypad>();
			pad.CatalogId = look.Id;
			var surface = CircuitKeypadLayout.Surface( body );
			check.Near( mount.Position + mount.Rotation.Forward * 1.47f - mount.Rotation.Up * 0.37f, surface.Position, 0.001f, "authored face origin" );
			check.Near( new Vector3( 0.34f, 7f, 10f ), surface.Scale, 0.001f, "authored face scale" );
			CircuitKeypadFace.UpdateFace( pad, -1, "*", surface );
			var first = Faces( scene );
			if ( first.Count != 1 ) return "first keypad update must create one standalone face";
			var face = first[0];
			check.True( CircuitKeypadFace.IsDetailed( pad ) && face.Root == face && face.NetworkMode == NetworkMode.Never &&
				face.Flags.HasFlag( GameObjectFlags.NotSaved ), "face is local, standalone and unsaved" );
			var caps = Caps( face );
			var legends = Legends( face );
			check.Equal( 14, caps.Count, "only the fourteen physical keys have caps" );
			check.Equal( 12, caps.Count( cap => cap.Model?.Name == "circuit/field/key.vmdl" ), "twelve regular keys" );
			check.Equal( 2, caps.Count( cap => cap.Model?.Name == "circuit/field/key_wide.vmdl" ), "two wide keys" );
			check.Equal( CircuitKeypadLayout.Display + 1, legends.Count, "initial legend count includes disabled components" );
			check.True( caps.All( cap => cap.Active && cap.Model is not null && !cap.Model.IsError &&
				cap.GameObject.WorldPosition.Distance( surface.Position ) < 24f ), "authored cap geometry is configured immediately" );
			for ( var key = 0; key < caps.Count && key < CircuitKeypadLayout.Display; key++ )
			{
				var cap = caps[key];
				if ( cap.Model is null || cap.Model.IsError ) return "invalid keypad cap " + key;
				var bounds = cap.Model.Bounds;
				var top = cap.GameObject.WorldTransform.PointToWorld( new Vector3( bounds.Maxs.x, bounds.Center.y, bounds.Center.z ) );
				var expected = surface.PointToWorld( CircuitKeypadLayout.Centre( key, true ) );
				check.Near( expected, top, 0.001f, "cap meets the picking plane " + key );
				var ray = new Ray( top + surface.Rotation.Forward * 10f, -surface.Rotation.Forward );
				check.Equal( key, CircuitKeypadLayout.PickFace( surface, ray, true ), "physical cap selects its own key " + key );
			}
			check.True( legends.All( legend => !legend.Active && !string.IsNullOrEmpty( legend.TextScope.Text ) ),
				"configured legends stay hidden on construction update" );
			check.Equal( 1, legends.Count( legend => legend.TextScope.Text == "*" ), "initial hidden display contains the mask" );

			CircuitKeypadFace.UpdateFace( pad, -1, "**", surface );
			var next = Faces( scene );
			check.True( next.Count == 1 && next[0] == face, "next update keeps the original face" );
			check.True( caps.Select( cap => cap.Id ).SequenceEqual( Caps( face ).Select( cap => cap.Id ) ) &&
				legends.Select( legend => legend.Id ).SequenceEqual( Legends( face ).Select( legend => legend.Id ) ),
				"next update retains the original cap and legend IDs" );
			check.True( legends.All( legend => legend.Active ), "next update reveals the legends" );
			check.Equal( 1, legends.Count( legend => legend.Active && legend.TextScope.Text == "**" ), "revealed display shows the current mask" );
			check.True( !legends.Any( legend => legend.TextScope.Text == "*" ), "revealed display does not retain the old mask" );

			CircuitKeypadFace.UpdateFace( pad, -1, "**", surface );
			check.True( legends.All( legend => legend.Active ), "unchanged updates keep the legends visible" );
			CircuitKeypadFace.Release( pad );
			check.True( !CircuitKeypadFace.IsDetailed( pad ) && (!face.IsValid() || face.IsDestroyed), "release retires the standalone face" );

			CircuitKeypadFace.UpdateFace( pad, -1, "**", surface );
			var recreated = Faces( scene );
			if ( recreated.Count != 1 ) return "reactivation must create one standalone face";
			var fresh = recreated[0];
			var freshLegends = Legends( fresh );
			check.True( fresh != face && freshLegends.Count == legends.Count && freshLegends.All( legend => !legend.Active ),
				"recreated face hides its new legends during construction" );
			CircuitKeypadFace.UpdateFace( pad, -1, "**", surface );
			check.True( freshLegends.All( legend => legend.Active ) &&
				freshLegends.Count( legend => legend.TextScope.Text == "**" ) == 1, "unchanged mask still reveals the recreated face" );
		}
		finally
		{
			if ( pad.IsValid() ) CircuitKeypadFace.Release( pad );
			rig.Dispose();
		}
		return check.Result();
	}

	static List<GameObject> Faces( Scene scene ) => scene.GetAllObjects( true )
		.Where( root => root.Name == FaceName && root.Active && !root.IsDestroyed ).ToList();

	static List<ModelRenderer> Caps( GameObject face ) => face.Children
		.Select( child => child.GetComponent<ModelRenderer>( true ) ).Where( cap => cap.IsValid() ).ToList();

	static List<TextRenderer> Legends( GameObject face ) => face.Children
		.Select( child => child.GetComponent<TextRenderer>( true ) ).Where( legend => legend.IsValid() ).ToList();
}
