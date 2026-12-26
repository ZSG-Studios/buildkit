public static class CircuitFadeRestoreTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var original = new Color( 0.28f, 0.72f, 0.53f, 0.75f );
			var repaint = new Color( 0.9f, 0.1f, 0.4f, 0.6f );
			var source = (CircuitConstant)rig.Spawn( "input.constant" );
			Ownable.Set( source.GameObject, Connection.Local );
			Drive( source, 0 );

			var before = Block( rig, "fade_cu_before", new Vector3( -6144, 2304, 7168 ) );
			var beforeRoot = before.GameObject;
			beforeRoot.Enabled = true;
			if ( !CircuitDoorTarget.ReadyBlock( before, beforeRoot ) ) return "source block geometry not ready";
			before.Renderer.Tint = original;
			var door = Door( beforeRoot );
			if ( rig.Wire( source, "Out", door, "Open" ) is not null ) return "source Hold wire refused";

			Drive( source, 1 );
			door.AdvanceFade( 0.2f );
			check.True( Open( door ) && before.Renderer.Tint == original.WithAlpha( original.a * 0.55f ) &&
				PassesBlock( before ), "live Hold opens, fades and releases the original block" );
			Drive( source, 0 );
			door.AdvanceFade( 0.045f );
			var fading = door.FadeActive;
			var open = door.IsOpen;
			var originalTint = door.OriginalTint;
			var saved = door.SavedBlockTint;
			var partial = before.Renderer.Tint;
			if ( open || CircuitTestRig.Bool( door, "IsOpen" ) || !fading || originalTint != original ||
				saved is null || saved.Value != original || partial.a <= 0f || partial.a >= original.a || PassesBlock( before ) )
				return "expected a solid block partway through a wired close with the original tint recorded";

			// Recreate the relevant scene properties on a fresh body. The captured sync
			// values are overlaid only after activation, as in the same-session CT probe.
			var block = Block( rig, "fade_cu_restored", new Vector3( -6400, 2304, 7168 ) );
			var root = block.GameObject;
			block.Renderer.Tint = partial;
			var restored = Door( root );
			restored.SavedBlockTint = saved;
			restored.Wires.Add( new CircuitWire { Format = 1, Source = source, Output = "Out", Input = "Open" } );
			root.Enabled = true;
			if ( !CircuitDoorTarget.ReadyBlock( block, root ) ) return "restored block geometry not ready";
			check.True( block.Renderer.Tint == original && restored.SavedBlockTint is null,
				"activation consumes the saved BuilderProp tint once" );

			restored.IsOpen = open;
			restored.FadeActive = fading;
			restored.OriginalTint = originalTint;
			CircuitSystem.Step( 0 );
			restored.AdvanceFade( 0.2f );
			check.True( !restored.IsOpen && !CircuitTestRig.Bool( restored, "IsOpen" ) &&
				restored.Owner == Connection.Local && restored.WireInto( "Open" )?.Source == source &&
				HitBlock( block ) && block.Renderer.Tint == original,
				"post-activation overlay keeps the owned, wired block closed and solid" );

			door.Enabled = false;
			block.Renderer.Tint = repaint;
			Drive( source, 1 );
			check.True( Open( restored ) && restored.OriginalTint == repaint && PassesBlock( block ),
				"first genuine open after restore snapshots the new RGB and alpha" );
			restored.AdvanceFade( 0.2f );
			check.True( block.Renderer.Tint == repaint.WithAlpha( repaint.a * 0.55f ), "next fade uses the repaint RGB" );

			Drive( source, 0 );
			restored.AdvanceFade( 0.045f );
			var closing = block.Renderer.Tint;
			check.True( !restored.IsOpen && !CircuitTestRig.Bool( restored, "IsOpen" ) &&
				HitBlock( block ) && closing.a > 0f && closing.a < repaint.a &&
				closing == repaint.WithAlpha( closing.a ), "genuine closing fade is partial and solid" );

			Drive( source, 1 );
			check.True( Open( restored ) && PassesBlock( block ) && restored.OriginalTint == repaint &&
				block.Renderer.Tint == closing, "reversal retains the unfaded repaint and current partial tint" );
			restored.AdvanceFade( 0.2f );
			Drive( source, 0 );
			restored.AdvanceFade( 0.2f );
			check.True( !restored.IsOpen && !CircuitTestRig.Bool( restored, "IsOpen" ) &&
				!restored.FadeActive && restored.SavedBlockTint is null && HitBlock( block ) &&
				block.Renderer.Tint == repaint, "completed close restores exact repainted RGBA and collision" );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static BuilderProp Block( CircuitTestRig rig, string name, Vector3 position )
	{
		var root = rig.Keep( new GameObject( false, name ) );
		root.WorldTransform = new Transform( position, Rotation.FromYaw( 31 ) );
		var block = root.AddComponent<BuilderProp>();
		block.Shape = BuilderCatalog.Shape.Box;
		block.Size = new Vector3( 8, 48, 96 );
		block.Renderer = root.AddComponent<ModelRenderer>();
		block.Collider = root.AddComponent<ModelCollider>();
		block.Rebuild();
		root.AddComponent<Rigidbody>().MotionEnabled = false;
		Ownable.Set( root, Connection.Local );
		return block;
	}

	static CircuitFadingDoor Door( GameObject root )
	{
		var door = root.AddComponent<CircuitFadingDoor>();
		door.CatalogId = "control.fading_door";
		door.Activation = CircuitDoorActivation.Hold;
		return door;
	}

	static bool Open( CircuitFadingDoor door ) =>
		door.IsOpen && CircuitTestRig.Bool( door, "IsOpen" ) && door.FadeActive;

	static bool PassesBlock( BuilderProp block ) => Walk( block, true );

	static bool HitBlock( BuilderProp block ) => Walk( block, false );

	static bool Walk( BuilderProp block, bool through )
	{
		var root = block.GameObject;
		var centre = root.WorldTransform.PointToWorld( block.Renderer.Model.Bounds.Center );
		var axis = root.WorldRotation.Forward * 24f;
		return through ? CircuitDoorWalk.Through( root, centre, axis ) : CircuitDoorWalk.Stopped( root, centre, axis );
	}

	static void Drive( CircuitConstant source, float value )
	{
		CircuitSystem.Step( 0 );
		source.Value = value;
		CircuitSystem.Step( 0 );
	}
}
