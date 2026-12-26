public static class CircuitFadingDoorTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var go = rig.Keep( new GameObject( false, "prop99_static" ) );
			go.WorldPosition = new Vector3( 3072, -2048, 4096 );
			go.WorldRotation = Rotation.FromYaw( 37 );
			Ownable.Set( go, Connection.Local );
			var prop = go.AddComponent<Prop>();
			prop.IsStatic = true;
			prop.Model = Model.Cube;
			prop.Tint = new Color( 0.42f, 0.63f, 0.85f, 0.6f );
			var box = go.AddComponent<BoxCollider>();
			box.Scale = new Vector3( 12, 72, 84 );
			box.Center = new Vector3( 0, 24, 0 );
			var unused = go.AddComponent<BoxCollider>();
			unused.Enabled = false;
			go.Enabled = true;
			var model = go.GetComponent<ModelRenderer>( true );
			check.True( model.IsValid(), "prop has renderer" );
			if ( !model.IsValid() ) return check.Result();
			var original = model.Tint;
			var saved = prop.Tint;
			var door = go.AddComponent<CircuitFadingDoor>();
			door.CatalogId = "control.fading_door";
			check.True( prop.Tint == saved && model.Tint == original && !unused.Enabled, "attach leaves existing state intact" );
			door.Seconds = float.NaN;
			check.Equal( 3f, door.Seconds, "nonfinite default" );
			door.Seconds = 90;
			check.Equal( 30f, door.Seconds, "upper limit" );
			door.Seconds = 0;
			check.Equal( 0.25f, door.Seconds, "lower limit" );
			door.Seconds = 3;
			rig.Feed( door, "Open", true );
			check.True( !door.IsOpen && !box.Tags.Has( "noclip" ) && model.Enabled, "no opening by bare input" );
			rig.Feed( door, "Open", false );
			var source = (CircuitConstant)rig.Spawn( "input.constant" );
			var stop = (CircuitConstant)rig.Spawn( "input.constant" );
			source.Value = 0;
			stop.Value = 0;
			Ownable.Set( source.GameObject, Connection.Local );
			Ownable.Set( stop.GameObject, Connection.Local );
			CircuitSystem.Step( 0 );
			check.True( rig.Wire( source, "Out", door, "Open" ) is null, "link opener" );
			check.True( rig.Wire( stop, "Out", door, "Close" ) is null, "link closer" );
			Drive( source, 1 );
			check.True( door.IsOpen && door.Output( "IsOpen" ).IsOn && box.Tags.Has( "noclip" ) && model.Enabled, "pulse releases collision before fade" );
			door.AdvanceFade( 0.09f );
			check.True( model.Enabled && MathF.Abs( model.Tint.a - original.a * 0.775f ) < 0.001f && prop.Tint == saved && box.Tags.Has( "noclip" ), "visible halfway" );
			door.AdvanceFade( 0.1f );
			check.True( model.Enabled && box.Tags.Has( "noclip" ) && model.Tint == original.WithAlpha( original.a * 0.55f ), "open door stays translucent" );
			door.RunThink( 3.1f );
			check.True( !box.Tags.Has( "noclip" ) && model.Enabled && model.Tint.a > 0 && model.Tint.a < original.a, "closing collider is visible" );
			door.AdvanceFade( 0.2f );
			check.True( model.Tint == original, "closing restores original colour" );
			door.RunEvaluate();
			check.True( !door.IsOpen && !door.Output( "IsOpen" ).IsOn && !box.Tags.Has( "noclip" ) && model.Enabled, "held high after timeout stays shut" );
			TintCycle( check, door, model, box, source, original );
			Drive( source, 0 );
			Drive( source, 1 );
			Drive( source, 0 );
			check.True( door.IsOpen, "short pulse holds" );
			Drive( stop, 1 );
			Drive( source, 1 );
			Drive( stop, 0 );
			check.True( !door.IsOpen && !box.Tags.Has( "noclip" ) && model.Enabled, "close wins and release does not retrigger" );
			Drive( source, 0 );
			Drive( source, 1 );
			check.True( door.IsOpen, "fresh pulse after close" );
			door.AdvanceFade( 0.09f );
			door.Enabled = false;
			check.True( model.Tint == original, "disable mid-fade restores tint" );
			check.True( !door.IsOpen && model.Enabled && !box.Tags.Has( "noclip" ), "disable restores both" );
			door.Enabled = true;
			CircuitSystem.Step( 0 );
			check.True( !door.IsOpen && model.Enabled && !box.Tags.Has( "noclip" ), "no replay on reattach" );
			Drive( source, 0 );
			Drive( source, 1 );
			check.True( door.IsOpen, "reactivated door works" );
			var obstacle = rig.Keep( new GameObject( false, "prop99_obstruction" ) );
			obstacle.Tags.Add( "player" );
			obstacle.WorldPosition = go.WorldPosition + go.WorldRotation * new Vector3( 0, 53, 0 );
			obstacle.AddComponent<BoxCollider>().Scale = new Vector3( 8, 8, 48 );
			obstacle.Enabled = true;
			door.RunThink( 4 );
			check.True( door.IsOpen && box.Tags.Has( "noclip" ), "tagged obstruction delays closure" );
			obstacle.Enabled = false;
			door.RunThink( 0.11f );
			check.True( !door.IsOpen && !box.Tags.Has( "noclip" ), "clear passage closes on next allowed check" );
			Drive( source, 0 );
			Drive( source, 1 );
			check.True( door.IsOpen, "fresh pulse after obstruction" );
			source.Enabled = false;
			CircuitSystem.Step( 0 );
			check.True( !door.IsOpen && model.Enabled && !box.Tags.Has( "noclip" ), "inactive opener revoked" );
			check.True( !unused.Enabled && saved == prop.Tint && door.Owner == Connection.Local, "disabled collider and ownership unchanged" );
			NativeProp( rig, check );
			Blockout( rig, check );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void TintCycle( CircuitCheck check, CircuitFadingDoor door, ModelRenderer renderer, BoxCollider box,
		CircuitConstant source, Color original )
	{
		door.Activation = CircuitDoorActivation.Hold;
		Drive( source, 0 );
		Drive( source, 1 );
		check.True( door.IsOpen && box.Tags.Has( "noclip" ) && door.FadeActive && door.OriginalTint == original &&
			original.a > 0f && original.a < 1f, "opening snapshots the full original partial tint" );
		door.AdvanceFade( 0.2f );
		check.True( renderer.Enabled && renderer.Tint == original.WithAlpha( original.a * 0.55f ),
			"full fade preserves the original RGB" );

		Drive( source, 0 );
		door.AdvanceFade( 0.045f );
		var partial = renderer.Tint;
		check.True( !door.IsOpen && !box.Tags.Has( "noclip" ) && door.FadeActive && door.OriginalTint == original &&
			partial.a > 0f && partial.a < original.a && partial == original.WithAlpha( partial.a ),
			"closing restores collision and retains the snapshot through the partial fade" );
		Drive( source, 1 );
		check.True( door.IsOpen && box.Tags.Has( "noclip" ) && door.FadeActive && door.OriginalTint == original &&
			renderer.Tint == partial, "reopening mid-fade keeps the original snapshot and current tint" );
		door.AdvanceFade( 0.2f );
		Drive( source, 0 );
		door.AdvanceFade( 0.2f );
		check.True( !door.IsOpen && !door.FadeActive && !box.Tags.Has( "noclip" ) && renderer.Tint == original,
			"completed close restores the exact original RGBA after reversal" );

		var repaint = new Color( 0.71f, 0.24f, 0.38f, 0.45f );
		renderer.Tint = repaint;
		door.AdvanceFade( 0.2f );
		check.True( !door.FadeActive && renderer.Tint == repaint, "idle closed door leaves a fresh repaint alone" );
		Drive( source, 1 );
		check.True( door.IsOpen && box.Tags.Has( "noclip" ) && door.FadeActive && door.OriginalTint == repaint,
			"next open snapshots the new RGBA" );
		door.AdvanceFade( 0.2f );
		check.True( renderer.Tint == repaint.WithAlpha( repaint.a * 0.55f ), "next fade uses the new RGB" );
		Drive( source, 0 );
		door.AdvanceFade( 0.2f );
		check.True( !door.IsOpen && !door.FadeActive && !box.Tags.Has( "noclip" ) && renderer.Tint == repaint,
			"next close restores the new RGBA exactly" );

		renderer.Tint = original;
		door.Activation = CircuitDoorActivation.Timed;
	}

	// A stock prop with its native physics only, no injected collider or renderer.
	static void NativeProp( CircuitTestRig rig, CircuitCheck check )
	{
		var go = rig.Keep( new GameObject( false, "prop99_native" ) );
		go.WorldPosition = new Vector3( 3344, -2048, 4096 );
		go.WorldRotation = Rotation.FromYaw( 26 );
		Ownable.Set( go, Connection.Local );
		var prop = go.AddComponent<Prop>();
		prop.Model = Model.Load( "models/sbox/home/tv/tv.vmdl" );
		prop.Tint = new Color( 0.72f, 0.81f, 0.46f, 0.55f );
		go.Enabled = true;
		var body = go.GetComponent<Rigidbody>( true );
		var renderer = go.GetComponent<ModelRenderer>( true );
		check.True( body.IsValid() && renderer.IsValid(), "native movable prop has body and renderer" );
		if ( !body.IsValid() || !renderer.IsValid() ) return;
		var saved = prop.Tint;
		var tint = renderer.Tint;
		var pose = go.WorldTransform;
		var center = pose.Position + pose.Rotation * (prop.Model.Bounds.Center * pose.Scale);
		var axis = pose.Rotation.Forward * 48f;
		check.True( go.Scene.Trace.Ray( center - axis, center + axis ).Run().GameObject == go, "stock prop starts solid" );
		var input = (CircuitConstant)rig.Spawn( "input.constant" );
		Ownable.Set( input.GameObject, Connection.Local );
		var door = go.AddComponent<CircuitFadingDoor>();
		door.CatalogId = "control.fading_door";
		check.True( rig.Wire( input, "Out", door, "Open" ) is null, "native trigger" );
		foreach ( var movable in new bool[] { true, false } )
		{
			body.MotionEnabled = movable;
			Drive( input, 0 );
			Drive( input, 1 );
			door.AdvanceFade( 0.2f );
			check.True( door.IsOpen && renderer.Enabled && renderer.Tint == tint.WithAlpha( tint.a * 0.55f ) && prop.Tint == saved, "native prop faded without editing saved tint" );
			check.True( CircuitDoorWalk.Through( go, center, axis ), "native prop passable" );
			door.Enabled = false;
			check.True( body.MotionEnabled == movable && renderer.Enabled && renderer.Tint == tint && prop.Tint == saved, "disable restores native physics and tint" );
			check.True( CircuitDoorWalk.Stopped( go, center, axis ), "native prop solid again" );
			check.True( go.WorldPosition == pose.Position && go.WorldRotation == pose.Rotation && go.WorldScale == pose.Scale &&
				door.Owner == Connection.Local, "original pose and ownership" );
			door.Enabled = true;
			CircuitSystem.Step( 0 );
		}
	}

	static void Blockout( CircuitTestRig rig, CircuitCheck check )
	{
		var go = rig.Keep( new GameObject( false, "circuit_door_blockout" ) );
		go.WorldTransform = new Transform( new Vector3( -4096, 2304, 7168 ), Rotation.FromYaw( 31 ) );
		var block = go.AddComponent<BuilderProp>();
		block.Shape = BuilderCatalog.Shape.Box;
		block.Size = new Vector3( 8, 48, 96 );
		block.Renderer = go.AddComponent<ModelRenderer>();
		block.Collider = go.AddComponent<ModelCollider>();
		block.Rebuild();
		var body = go.AddComponent<Rigidbody>();
		body.MotionEnabled = false;
		Ownable.Set( go, Connection.Local );
		go.Enabled = true;
		var pose = go.WorldTransform;
		var model = block.Renderer.Model;
		check.True( CircuitDoorTarget.ReadyBlock( block, go ), "builder geometry ready" );
		if ( !CircuitDoorTarget.ReadyBlock( block, go ) ) return;
		var tint = new Color( 0.28f, 0.72f, 0.53f, 0.7f );
		block.Renderer.Tint = tint;
		var centre = pose.PointToWorld( model.Bounds.Center );
		var span = pose.Rotation.Forward * 24f;
		check.True( go.Scene.Trace.Ray( centre - span, centre + span ).Run().GameObject == go, "blockout starts solid" );
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = "control.fading_door", Surface = pose, WeldTo = go
		} );
		var door = go.GetComponent<CircuitFadingDoor>();
		check.True( result.Ok && result.Object.IsValid() && door.IsValid(), "attach to actual generated blockout" );
		if ( !result.Ok || !result.Object.IsValid() || !door.IsValid() ) return;
		var marker = rig.Keep( result.Object );
		var source = (CircuitConstant)rig.Spawn( "input.constant" );
		Ownable.Set( source.GameObject, Connection.Local );
		Drive( source, 0 );
		check.True( rig.Wire( source, "Out", door, "Open" ) is null, "wire blockout" );
		Drive( source, 1 );
		door.AdvanceFade( 0.2f );
		check.True( door.IsOpen && block.Renderer.Tint.a == tint.a * 0.55f && CircuitDoorWalk.Through( go, centre, span ),
			"generated barrier fades and becomes passable" );
		check.True( door.FadeActive && door.OriginalTint == tint && block.Renderer.Tint == tint.WithAlpha( tint.a * 0.55f ),
			"blockout snapshots its renderer's original partial RGBA" );
		var obstacle = rig.Keep( new GameObject( false, "blockout_obstruction" ) );
		obstacle.Tags.Add( "player" );
		obstacle.WorldPosition = centre;
		obstacle.AddComponent<BoxCollider>().Scale = new Vector3( 8, 8, 32 );
		obstacle.Enabled = true;
		var runner = CircuitTickRunner.Ensure( go.Scene );
		marker.Destroy();
		runner.OnUndone( new UndoEvent { Objects = new List<GameObject> { marker } } );
		CircuitSystem.Step( 0.125f );
		check.True( door.IsValid() && door.IsOpen && block.Renderer.Tint.a == tint.a * 0.55f, "occupied undo remains open" );
		obstacle.Enabled = false;
		CircuitSystem.Step( 0.125f );
		check.True( !go.GetComponent<CircuitFadingDoor>( true ).IsValid() && go.GetComponent<BuilderProp>() == block &&
			block.Renderer.Model == model && block.Collider.Model == model && block.Renderer.Tint == tint &&
			!body.MotionEnabled && CircuitDoorTarget.OwnedBy( go, Connection.Local.Id ), "clear undo restores the owned blockout" );
		check.True( CircuitDoorWalk.Stopped( go, centre, span ), "blockout solid after undo" );
	}

	static void Drive( CircuitConstant source, float value )
	{
		CircuitSystem.Step( 0 );
		source.Value = value;
		CircuitSystem.Step( 0 );
	}
}
