/// <summary>
/// An extension with its own object (CircuitExtensions.Body) is placed by the spawn tool as that
/// object, keeping its shape, and its settings reach it both at placement and live from Wire.
/// </summary>
public static class CircuitExtensionBodyTests
{
	public static string Run()
	{
		const string id = "fixture.mount";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var factory = new CircuitCatalogFactory();
		var policy = CircuitPolicy.Current();
		var spawnRate = policy.SpawnsPerSecond;
		var holder = new GameObject( player.GameObject, true, "circuit_test_extension_body" );
		var spawn = holder.AddComponent<CircuitSpawnTool>( false );
		var listener = rig.Object( "circuit_test_listener" ).AddComponent<CircuitTestListener>();
		CircuitCatalogEntry registered = null;
		try
		{
			CircuitLimits.Reset();
			policy.SpawnsPerSecond = 0;
			if ( !CircuitExtensions.Register( 1, id, "Fixture mount", "Extra devices", "cable",
				"circuit/field/button.vmdl", factory.CreateButton, () => new CircuitButtonDraft() ) )
				return "extension registration failed";
			registered = CircuitExtensions.Find( id );
			check.True( CircuitExtensions.Body( registered, () =>
			{
				var made = new GameObject( false, "circuit_test_mount" );
				made.AddComponent<ModelRenderer>().Model = Model.Load( "circuit/field/button.vmdl" );
				made.AddComponent<BoxCollider>().Scale = new Vector3( 24, 24, 24 );
				made.AddComponent<Rigidbody>();
				new GameObject( made, true, "moving_part" );
				return made;
			} ), "body registration" );

			var surface = rig.Object( "circuit_test_surface", new Vector3( 0, 0, 500 ) );
			surface.Tags.Add( "world" );
			var point = new ToolMode.SelectionPoint { GameObject = surface, LocalTransform = new Transform( Vector3.Zero, Rotation.LookAt( Vector3.Up ) ) };
			spawn.Spawn( point, id, "{\"OnValue\":5}" );
			check.Equal( 1, listener.Posted, "the spawn tool placed it" );
			var go = rig.Keep( listener.Created?.FirstOrDefault() );
			var part = go?.Components.Get<CircuitButton>( FindMode.EverythingInSelf );
			if ( part is null ) { check.True( false, "no component on the body" ); return check.Result(); }
			check.True( go.Children.Any( x => x.Name == "moving_part" ), "kept its own hierarchy" );
			check.Equal( 1, go.Components.GetAll<BoxCollider>().Count(), "no extra Circuit collider" );
			check.True( go.Enabled && go.WorldRotation.Up.Dot( Vector3.Up ) > 0.99f, "stands on the surface" );
			check.True( go.GetComponent<Rigidbody>()?.MotionEnabled == false, "frozen on the world" );
			check.Near( 5, part.OnValue, 0.0001f, "placement settings applied" );
			check.Equal( id, part.CatalogId, "catalog id" );

			check.True( CircuitCatalogSheet.HasLiveFields( CircuitCatalogSheet.LiveDraft( part ) ), "Wire offers its settings" );
			// Wire itself only sends this from an equipped Toolgun, so ask the host path it calls.
			var reached = false;
			var reason = CircuitWireSettings.Apply( new CircuitEditRequest
			{
				Caller = Connection.Local, Target = part, Entry = id, Settings = "{\"OnValue\":7}",
				Hooks = new CircuitPlaceHooks { Apply = ( target, data ) => reached = target == part }
			} );
			check.Equal( null, reason, "the host accepts a live change" );
			check.True( reached, "and hands it to the placed part" );

			Player.RunUndo( Connection.Local );
			check.True( !go.IsValid() || go.IsDestroyed, "undo removes it" );
		}
		catch ( Exception error ) { return "threw: " + error.ToString().Replace( "\n", " " ); }
		finally
		{
			CircuitExtensions.Unregister( registered );
			holder.Destroy();
			policy.SpawnsPerSecond = spawnRate;
			CircuitLimits.Reset();
			rig.Dispose();
		}
		return check.Result();
	}
}
