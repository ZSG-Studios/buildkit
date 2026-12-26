/// <summary>Exercise the spawn boundary and the runner's real undo callback on an existing prop.</summary>
public static class CircuitDoorAttachTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var go = rig.Keep( new GameObject( false, "circuit_test_attach" ) );
			go.WorldPosition = new Vector3( -3072, 2048, 4096 );
			go.WorldRotation = Rotation.FromYaw( 31 );
			var prop = go.AddComponent<Prop>();
			prop.IsStatic = true;
			prop.Model = Model.Cube;
			prop.Tint = new Color( 0.3f, 0.5f, 0.7f, 0.6f );
			var box = go.AddComponent<BoxCollider>();
			box.Scale = Model.Cube.Bounds.Size;
			Ownable.Set( go, Connection.Local );
			go.Enabled = true;
			var original = go.WorldTransform;
			var tint = prop.Tint;
			var owner = go.GetComponent<Ownable>( true );
			var request = new CircuitSpawnRequest
			{
				Caller = Connection.Local, Entry = "control.fading_door", Surface = original, WeldTo = go
			};
			var result = CircuitSpawner.Spawn( request );
			check.True( result.Ok && result.Object.IsValid() && result.Object.Root != go, "only a separate marker is returned " + result.Reason );
			if ( !result.Ok || !result.Object.IsValid() || result.Object.Root == go ) return check.Result();
			var marker = rig.Keep( result.Object );
			var door = go.GetComponent<CircuitFadingDoor>( true );
			check.True( door.IsValid() && door.Active && door.CatalogId == request.Entry, "active on original root" );
			if ( !door.IsValid() ) return check.Result();
			var duplicate = CircuitSpawner.Spawn( request );
			check.True( !duplicate.Ok && !duplicate.Object.IsValid() && go.GetComponent<CircuitFadingDoor>( true ) == door, "duplicate refused" );

			var source = (CircuitConstant)rig.Spawn( "input.constant" );
			Ownable.Set( source.GameObject, Connection.Local );
			source.Value = 0;
			check.True( rig.Wire( source, "Out", door, "Open" ) is null, "wire to attachment" );
			CircuitSystem.Step( 0 );
			source.Value = 1;
			CircuitSystem.Step( 0 );
			door.AdvanceFade( 0.2f );
			check.True( door.IsOpen && box.Tags.Has( "noclip" ), "open before undo" );

			var runner = CircuitTickRunner.Ensure( go.Scene );
			runner.OnUndone( new UndoEvent { Objects = new List<GameObject> { go } } );
			check.True( door.IsValid() && door.IsOpen, "unrelated undo ignored" );
			var undo = new UndoEvent { Objects = new List<GameObject> { marker } };
			marker.Destroy();
			runner.OnUndone( undo );
			check.True( !CircuitSystem.State().Live.Contains( door ) && !go.GetComponent<CircuitFadingDoor>( true ).IsValid(), "exact attachment removed" );
			check.True( go.IsValid() && !go.IsDestroyed && go.Enabled && !box.Tags.Has( "noclip" ) && prop.IsStatic && prop.Tint == tint, "original collision and tint restored" );
			check.True( owner == go.GetComponent<Ownable>( true ) && owner.Owner == Connection.Local, "same owner" );
			check.Near( original.Position, go.WorldPosition, 0.001f, "same position" );
			check.Near( original.Rotation.Forward, go.WorldRotation.Forward, 0.001f, "same rotation" );
			check.Near( original.Scale, go.WorldScale, 0.001f, "same scale" );

			var again = CircuitSpawner.Spawn( request );
			check.True( again.Ok, "reattach after undo" );
			if ( again.Ok )
			{
				var replacement = go.GetComponent<CircuitFadingDoor>( true );
				runner.OnUndone( undo );
				check.True( replacement.IsValid() && replacement != door, "old marker cannot detach replacement" );
				again.Object.DestroyImmediate();
				check.True( replacement.IsValid(), "marker cleanup is not undo" );
			}
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}
}
