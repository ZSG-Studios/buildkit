/// <summary>Check mounted gate markings, the authored Chip, and physical keypad alignment.</summary>
public static class CircuitFaceMarkTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene.Camera;
		if ( !camera.IsValid() ) return "A playing camera is required";
		var pool = CircuitLookPanels.Ensure( scene );
		var rig = new CircuitTestRig();
		try
		{
			var mount = rig.Object( "test_gate_material" );
			var renderer = mount.AddComponent<ModelRenderer>();
			var groups = new HashSet<string>();
			foreach ( var entry in CircuitCatalog.All() )
			{
				if ( !entry.IsGate ) continue;
				var look = CircuitLooks.Find( entry.Id );
				check.True( look?.ModelPath == "circuit/field/gate.vmdl", entry.Id + " has the authored gate body" );
				if ( look is null ) continue;
				renderer.Model = look.Model();
				CircuitField.Fit( look, renderer, null );
				var group = entry.Id.Replace( '.', '_' );
				check.True( renderer.MaterialGroup == group && groups.Add( group ), entry.Id + " binds its unique operation material" );
			}
			check.Equal( CircuitCatalog.Gates().Count(), groups.Count, "every gate marking binds" );

			var view = camera.WorldRotation;
			var centre = camera.WorldPosition + view.Forward * 90f;
			var rotation = Rotation.LookAt( -view.Forward, view.Up ) * new Angles( 0, 0, 32 ).ToRotation();
			foreach ( var id in new[] { "gate.add", "gate.vector_length", "chip" } )
			{
				var root = Place( check, rig, id, centre, rotation );
				if ( !root.IsValid() ) continue;
				var body = root.GetComponent<ModelRenderer>();
				var slug = id == "chip" ? "chip" : "gate";
				check.True( CircuitField.Uses( root, slug ), id + " uses its mounted marking mesh" );
				root.WorldScale *= new Vector3( 1.5f, 0.75f, 0.5f );
				root.WorldRotation *= new Angles( 0, 0, 19 ).ToRotation();
				Refresh( pool );
				if ( id != "chip" && body.IsValid() )
					check.Equal( id.Replace( '.', '_' ), body.MaterialGroup, id + " keeps the operation material after transform" );
				check.True( pool.TextFor( root ) is null, id + " never adds a second text marking" );
				root.WorldPosition = centre + view.Forward * (CircuitLookPanels.Distance + 5f);
				Refresh( pool );
				check.True( pool.TextFor( root ) is null, id + " leaves no out-of-range text slot" );
			}
			foreach ( var id in new[] { "input.button", "input.numpad", "input.numpad_output", "input.pod", "input.keypad" } )
				CheckKeys( check, pool, rig, id, centre, rotation );
			check.True( pool.GameObject.Children.Count() <= CircuitLookPanels.MaxPanels, "markings do not consume extra panels" );
		}
		finally
		{
			rig.Dispose();
			pool.Refresh();
		}
		return check.Result();
	}

	static GameObject Place( CircuitCheck check, CircuitTestRig rig, string id, Vector3 centre, Rotation rotation )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = id, Surface = new Transform( centre, rotation )
		} );
		check.True( result.Ok && result.Object.IsValid(), id + " placed: " + result.Reason );
		var root = rig.Keep( result.Object );
		if ( root.IsValid() ) root.Enabled = true;
		return root;
	}

	static void CheckKeys( CircuitCheck check, CircuitLookPanels pool, CircuitTestRig rig, string id, Vector3 centre, Rotation rotation )
	{
		var root = Place( check, rig, id, centre, rotation );
		if ( !root.IsValid() ) return;
		var renderer = root.GetComponent<ModelRenderer>();
		check.True( renderer.IsValid() && renderer.Model is not null && !renderer.Model.IsError &&
			renderer.Model.Name == CircuitField.PathFor( id ), id + " uses its exact field asset" );
		Refresh( pool );
		if ( id == "input.keypad" )
		{
			check.True( pool.TextFor( root ) is null, "physical keypad has no pooled second label" );
			var box = root.GetComponent<BoxCollider>();
			check.True( box.IsValid(), "keypad casting has a collider" );
			if ( !box.IsValid() ) return;
			var surface = CircuitKeypadLayout.Surface( root );
			check.Near( new Vector3( 1.81f, 7, 10 ), box.Scale * root.WorldScale, 0.001f, "keypad casting" );
			// The wall keypad's wells are modelled lower than the housing centre, to clear the name tag above them.
			check.Near( centre + rotation.Forward * 1.81f - rotation.Up * CircuitKeypadLayout.Drop, surface.PointToWorld( Vector3.Forward ), 0.005f, "keypad cap plane" );
			for ( var key = 0; key < 14; key++ )
			{
				var cap = surface.PointToWorld( CircuitKeypadLayout.Centre( key, true ) );
				var ray = new Ray( cap + rotation.Forward * 32f, -rotation.Forward );
				check.Equal( key, CircuitKeypadLayout.Pick( root, ray ), "keypad hit " + key );
			}
			return;
		}
		var value = root.GetComponent<CircuitComponent>().FieldText;
		check.Equal( string.IsNullOrEmpty( value ) || id == "input.button" ? null : value,
			pool.TextFor( root ), id + " only shows its authored face and live device readout" );
	}

	static void Refresh( CircuitLookPanels pool )
	{
		var passes = CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 3;
		for ( var i = 0; i < passes; i++ ) pool.Refresh();
	}
}
