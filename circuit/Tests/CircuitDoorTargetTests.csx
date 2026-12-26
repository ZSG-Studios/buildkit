/// <summary>Run on an isolated host with an empty player undo history.</summary>
public static class CircuitDoorTargetTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		if ( caller is null || !caller.IsHost || !player.IsValid() || Connection.All.Count() != 1 )
			return "requires disposable solo host";
		var check = new CircuitCheck();
		var root = new GameObject( false, "circuit_test_door_target" );
		var block = new GameObject( false, "circuit_test_door_blockout" );
		var holder = new GameObject( player.GameObject, true, "circuit_test_door_gun" );
		var observer = new GameObject( true, "circuit_test_door_events" );
		try
		{
			var listener = observer.AddComponent<CircuitTestListener>();
			var tool = holder.AddComponent<CircuitSpawnTool>( false );
			tool.Choose( "control.fading_door" );
			var pose = new Transform( new Vector3( 0, 0, 8100 ), Rotation.FromYaw( 25 ) );
			root.WorldTransform = pose;
			root.Tags.Add( "removable" );
			var prop = root.AddComponent<Prop>();
			prop.Model = Model.Cube;
			var tint = new Color( 0.4f, 0.7f, 0.8f, 0.6f );
			prop.Tint = tint;
			var box = root.AddComponent<BoxCollider>();
			box.Scale = prop.Model.Bounds.Size;
			box.Center = prop.Model.Bounds.Center;
			var body = root.AddComponent<Rigidbody>();
			body.MotionEnabled = false;
			root.Enabled = true;
			var child = new GameObject( root, true, "circuit_test_door_hit" );
			var point = new ToolMode.SelectionPoint { GameObject = root, LocalTransform = new Transform( Vector3.Zero, Rotation.Identity ) };
			check.Equal( null, CircuitDoorTarget.Find( null, caller ), "no hit" );
			check.Equal( null, CircuitDoorTarget.Find( root, caller ), "unowned prop" );
			check.True( !tool.Place.Validity( point ), "unowned preview refused" );
			Ownable.Set( observer, caller );
			check.Equal( null, CircuitDoorTarget.Find( observer, caller ), "owned non-prop" );
			Ownable.Set( root, caller );
			var owner = root.GetComponent<Ownable>( true );
			check.Equal( null, CircuitDoorTarget.Find( root, null ), "absent caller" );
			check.True( !CircuitDoorTarget.OwnedBy( root, Guid.NewGuid() ), "foreign owner id refused" );
			check.Equal( root, CircuitDoorTarget.Find( child, caller ), "child hit resolves to owned prop" );
			root.Tags.Add( "world" );
			check.Equal( null, CircuitDoorTarget.Find( root, caller ), "world" );
			root.Tags.Remove( "world" );
			root.Tags.Add( "player" );
			check.Equal( null, CircuitDoorTarget.Find( child, caller ), "player root" );
			root.Tags.Remove( "player" );
			child.DestroyImmediate();
			if ( !tool.Place.Validity( point ) ) return "owned prop preview refused";

			// Same serialized editable setting passed by the secondary-fire copy path.
			tool.Settings = "{\"Seconds\":7.25}";
			tool.Spawn( point, tool.Entry, tool.Settings );
			var door = root.GetComponent<CircuitFadingDoor>( true );
			if ( !door.IsValid() || listener.Posted != 1 ) return "expected one posted attachment";
			check.Near( 7.25f, door.Seconds, 0.001f, "copied interval applied to attached component" );
			check.Equal( 0, listener.Created?.Count ?? 0, "does not track the prop as a creation" );
			check.True( !tool.Place.Validity( point ), "duplicate attachment preview refused" );
			check.Equal( null, CircuitDoorTarget.Find( root, caller ), "already attached" );
			check.True( root.GetComponent<Ownable>( true ) == owner && owner.Owner == caller, "original ownership retained" );
			check.Equal( tint, prop.Tint, "attachment preserves alpha and colour" );
			check.Near( pose.Position, root.WorldPosition, 0.001f, "no translation" );
			check.Near( pose.Rotation.Forward, root.WorldRotation.Forward, 0.001f, "no rotation" );
			check.True( !box.Tags.Has( "noclip" ) && !body.MotionEnabled, "solid frozen prop" );
			Player.RunUndo( caller );
			check.True( listener.Undone is { Count: 1 } && listener.Undone[0] != root, "undo targets only a token" );
			check.True( root.IsValid() && !root.IsDestroyed && prop.IsValid() && owner.IsValid() && owner.Owner == caller,
				"undo preserves original prop and owner" );
			// Build Tool pieces own their generated renderer and collider without a Prop.
			block.WorldPosition = new Vector3( 0, 0, 8400 );
			block.Tags.Add( "removable" );
			var piece = block.AddComponent<BuilderProp>();
			piece.Shape = BuilderCatalog.Shape.Box;
			piece.Size = new Vector3( 8, 48, 96 );
			piece.Renderer = block.AddComponent<ModelRenderer>();
			piece.Collider = block.AddComponent<ModelCollider>();
			piece.Rebuild();
			block.AddComponent<Rigidbody>().MotionEnabled = false;
			block.Enabled = true;
			var model = piece.Renderer.Model;
			if ( model is null || model.IsError || piece.Collider.Model != model ) return "blockout rebuild failed";
			var hit = new GameObject( block, true, "circuit_test_blockout_hit" );
			check.Equal( null, CircuitDoorTarget.Find( block, caller ), "unowned blockout" );
			Ownable.Set( block, caller );
			check.Equal( block, CircuitDoorTarget.Find( hit, caller ), "owned blockout child" );
			var shape = piece.Collider;
			piece.Collider = hit.AddComponent<ModelCollider>();
			piece.Collider.Model = model;
			check.Equal( null, CircuitDoorTarget.Find( block, caller ), "reject child collider reference" );
			piece.Collider = shape;
			hit.DestroyImmediate();
			shape.Enabled = false;
			check.Equal( null, CircuitDoorTarget.Find( block, caller ), "disabled blockout collider" );
			shape.Enabled = true;
			shape.Model = Model.Cube;
			check.Equal( null, CircuitDoorTarget.Find( block, caller ), "mismatched blockout model" );
			shape.Model = model;
			var selection = new ToolMode.SelectionPoint { GameObject = block, LocalTransform = new Transform( Vector3.Zero, Rotation.Identity ) };
			if ( !tool.Place.Validity( selection ) ) return "owned blockout preview refused";
			tool.Spawn( selection, tool.Entry, tool.Settings );
			if ( !block.GetComponent<CircuitFadingDoor>( true ).IsValid() ) return "owned blockout attachment refused";
			check.True( !tool.Place.Validity( selection ), "duplicate blockout rejected" );
			Player.RunUndo( caller );
			check.True( block.IsValid() && !block.IsDestroyed && piece.IsValid() && CircuitDoorTarget.OwnedBy( block, caller.Id ),
				"undo preserves original blockout and owner" );
			check.True( shape.Enabled && shape.Model == model && piece.Renderer.Model == model, "blockout geometry preserved" );
			return check.Result();
		}
		finally
		{
			if ( block.IsValid() ) block.DestroyImmediate();
			if ( observer.IsValid() ) observer.DestroyImmediate();
			if ( holder.IsValid() ) holder.DestroyImmediate();
			if ( root.IsValid() ) root.DestroyImmediate();
		}
	}
}
