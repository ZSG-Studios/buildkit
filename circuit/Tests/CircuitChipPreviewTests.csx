/// <summary>The dedicated Chip ghost must match a placed Chip, including on rotated surfaces.</summary>
public static class CircuitChipPreviewTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			check.True( !CircuitChipTool.CanPreviewModel( null ), "no preview for a missing model" );
			check.True( !CircuitChipTool.CanPreviewModel( Model.Error ), "no preview for an error model" );
			check.True( !CircuitChipTool.CanPreviewModel( Model.Cube ), "a valid substitute cannot preview as a Chip" );
			Reject( check, "nonfinite position", new Transform( new Vector3( 0, float.PositiveInfinity, 0 ), Rotation.Identity ) );
			Reject( check, "nonfinite rotation", new Transform( Vector3.Zero, new Rotation( float.NaN, 0, 0, 1 ) ) );
			var look = CircuitLooks.Find( "chip" );
			check.True( look is not null && look.Field && look.ModelPath == "circuit/field/chip.vmdl", "Chip requires its authored body" );
			if ( look is not null ) check.Near( new Vector3( 9, 1.75f, 6 ), look.Size, 0.01f, "Chip width, depth and height" );
			Compare( check, rig, "rolled", new Transform( new Vector3( 65, 20, 50 ), new Angles( 18, 36, 17 ).ToRotation() ) );
			Compare( check, rig, "ceiling", new Transform( new Vector3( 65, 20, 90 ), new Angles( 90, 0, 0 ).ToRotation() ) );
			Compare( check, rig, "floor", new Transform( new Vector3( 10, 20, 30 ), new Angles( -90, 0, 0 ).ToRotation() ) );
			Compare( check, rig, "wall", new Transform( new Vector3( 60, 20, 30 ), Rotation.LookAt( Vector3.Left ) ) );
			Compare( check, rig, "tilted", new Transform( new Vector3( 110, 20, 30 ), new Angles( 27, 63, 11 ).ToRotation() ) );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void Reject( CircuitCheck check, string reason, Transform surface )
	{
		var accepted = CircuitChipTool.TryPreviewPlacement( surface, out var model, out _ );
		check.True( !accepted && model is null, reason + " suppresses the preview" );
	}

	static void Compare( CircuitCheck check, CircuitTestRig rig, string side, Transform surface )
	{
		var accepted = CircuitChipTool.TryPreviewPlacement( surface, out var model, out var ghost );
		check.True( accepted, side + " preview accepted" );
		check.True( model is not null && !model.IsError, side + " preview model loads" );
		if ( !accepted || model is null || model.IsError ) return;

		check.True( model.Name == "circuit/field/chip.vmdl" && model == CircuitLooks.Find( "chip" )?.Model(), side + " exact authored Chip" );
		check.Near( Vector3.One, ghost.Scale, 0.001f, side + " native scale" );
		var size = model.Bounds.Size;
		check.Near( new Vector3( 1.75f, 9, 6 ), size, 0.01f, side + " authored XYZ bounds" );
		check.Near( Vector3.Zero, model.Bounds.Center, 0.01f, side + " centered pivot" );
		var rear = model.Bounds.Center - Vector3.Forward * (size.x * 0.5f);
		check.Near( surface.Position, ghost.PointToWorld( rear ), 0.01f, side + " base contacts mount" );
		check.Near( surface.Rotation.Forward, ghost.Rotation.Forward, 0.001f, side + " surface normal" );
		check.Near( surface.Rotation.Up, ghost.Rotation.Up, 0.001f, side + " surface roll" );

		var spawned = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "chip", Surface = surface } );
		var go = rig.Keep( spawned.Object );
		check.True( spawned.Ok && go.IsValid(), side + " host spawns chip" );
		if ( !go.IsValid() ) return;
		var renderer = go.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
		var box = go.Components.Get<BoxCollider>( FindMode.EverythingInSelf );
		check.True( renderer is not null && renderer.Model == model, side + " preview and host models agree" );
		check.Near( go.WorldPosition, ghost.Position, 0.01f, side + " host centre" );
		check.Near( go.WorldRotation.Forward, ghost.Rotation.Forward, 0.001f, side + " host normal" );
		check.Near( go.WorldRotation.Up, ghost.Rotation.Up, 0.001f, side + " host roll" );
		check.Near( go.WorldScale, ghost.Scale, 0.0001f, side + " host scale" );
		check.True( box is not null, side + " host collider" );
		if ( box is null ) return;
		check.Near( size, go.WorldScale * box.Scale, 0.05f, side + " preview matches collider dimensions" );
		check.Near( model.Bounds.Center, box.Center, 0.01f, side + " collider centred on preview" );
	}
}
