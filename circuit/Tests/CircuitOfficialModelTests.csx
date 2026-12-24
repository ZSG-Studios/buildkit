/// <summary>Verify official field asset identity and exact physical fit on production placement.</summary>
public static class CircuitOfficialModelTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		foreach ( var entry in CircuitCatalog.All().Where( any => !any.IsExtension ).ToList() )
		{
			var path = CircuitField.PathFor( entry.Id );
			if ( entry.Id == "control.fading_door" )
			{
				check.True( path is null && CircuitLooks.Find( entry.Id ) is null, "fading property keeps the original prop body" );
				continue;
			}

			var look = CircuitLooks.Find( entry.Id );
			var model = string.IsNullOrEmpty( path ) ? null : Model.Load( path );
			check.True( !string.IsNullOrEmpty( path ) && path.StartsWith( "circuit/field/" ) &&
				look?.ModelPath == path && model is not null && !model.IsError && look.Model() == model &&
				CircuitLooks.Available( entry.Id ), entry.Id + " resolves to its exact mounted official model" );
		}
		check.True( CircuitField.PathFor( "nope.nope" ) is null && !CircuitLooks.Available( "nope.nope" ),
			"unknown ids have no body or valid preview" );
		check.Equal( "circuit/field/gate.vmdl", CircuitField.PathFor( "gate.add" ), "gate body" );
		check.Equal( "circuit/field/monitor.vmdl", CircuitField.PathFor( "display.monitor" ), "monitor body" );
		check.Equal( "circuit/field/monitor.vmdl", CircuitField.PathFor( "display.console_screen" ), "console shares the monitor body" );
		check.Equal( "circuit/field/cctv.vmdl", CircuitField.PathFor( "display.camera" ), "camera body" );
		check.Equal( "circuit/field/numpad.vmdl", CircuitField.PathFor( "input.numpad_output" ), "numpad output shares the numpad body" );
		check.Equal( "circuit/field/chip.vmdl", CircuitField.PathFor( "chip" ), "one authored Chip housing" );
		check.Equal( 320, CircuitMonitorView.FeedWidth, "fixed video feed width" );
		check.Equal( 180, CircuitMonitorView.FeedHeight, "fixed video feed height" );

		var rig = new CircuitTestRig();
		try
		{
			var surface = new Transform( new Vector3( -75, 25, 90 ), new Angles( 17, 53, 29 ).ToRotation() );
			CheckPlacement( check, rig, "input.button", surface, new Vector3( 2.525f, 4.98f, 6.06f ), 1f, 1f );
			CheckPlacement( check, rig, "input.keypad", surface, new Vector3( 1.81f, 7f, 10f ), 1f, 1f );
			CheckPlacement( check, rig, "chip", surface, new Vector3( 1.75f, 9f, 6f ), 1f, 1f );
			var console = CircuitLooks.Find( "display.console_screen" );
			check.True( console is not null && console.Face == CircuitLookFace.Console && console.Tint == Color.White,
				"authored Console keeps its terminal face and housing colour" );
			CheckPlacement( check, rig, "display.console_screen", surface, new Vector3( 1.5f, 41f, 23.5f ), 2f, 2f );
			foreach ( var requested in new[] { 0.5f, 1f, 2f, 3f } )
			{
				var tilted = new Transform( new Vector3( 10 + 150 * requested, 25, 90 ), new Angles( 23, 61, 17 ).ToRotation() );
				CheckPlacement( check, rig, "display.monitor", tilted, new Vector3( 1.5f, 41f, 23.5f ), requested, Math.Min( 2f, requested ) );
			}
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void CheckPlacement( CircuitCheck check, CircuitTestRig rig, string id, Transform surface,
		Vector3 nominal, float request, float factor )
	{
		var label = id + " at " + factor + "x";
		var look = CircuitLooks.Find( id );
		check.True( look is not null, label + " model is mounted" );
		if ( look is null ) return;
		var model = look.Model();
		check.True( model is not null && !model.IsError, label + " exact model is valid" );
		if ( model is null || model.IsError ) return;
		var reference = CircuitLooks.Place( surface, look );
		var preview = CircuitTvSize.Place( surface, look, request );
		check.Near( reference.Scale * factor, preview.Scale, 0.005f, label + " scales all axes" );
		check.Near( surface.Rotation.Forward, preview.Rotation.Forward, 0.001f, label + " faces away from mounting surface" );
		check.Near( surface.Rotation.Up, preview.Rotation.Up, 0.001f, label + " retains surface roll" );

		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id, Surface = surface, TvScale = request } );
		var root = rig.Keep( result.Object );
		check.True( result.Ok && root.IsValid(), label + " spawns: " + result.Reason );
		if ( !root.IsValid() ) return;
		var renderer = root.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
		var box = root.Components.Get<BoxCollider>( FindMode.EverythingInSelf );
		check.True( renderer.IsValid() && renderer.Model == model, label + " host uses the exact preview model" );
		check.True( box.IsValid(), label + " has a collider" );
		check.Near( preview.Position, root.WorldPosition, 0.01f, label + " host position matches preview" );
		check.Near( preview.Scale, root.WorldScale, 0.005f, label + " host scale matches preview" );
		check.Near( preview.Rotation.Forward, root.WorldRotation.Forward, 0.001f, label + " host outward axis matches preview" );
		check.Near( preview.Rotation.Up, root.WorldRotation.Up, 0.001f, label + " host roll matches preview" );
		if ( !box.IsValid() ) return;

		var halfDepth = Vector3.Forward * (box.Scale.x * 0.5f);
		var front = root.WorldTransform.PointToWorld( box.Center + halfDepth );
		check.Near( surface.Position, root.WorldTransform.PointToWorld( box.Center - halfDepth ), 0.01f, label + " collider rear is flush" );
		check.Near( nominal * factor, root.WorldScale * box.Scale, 0.05f, label + " exact collider dimensions" );
		check.Near( surface.Position + surface.Rotation.Forward * nominal.x * factor, front, 0.01f, label + " collider front centre" );

		// Keypad and Button rear cables protrude beyond their physical casting.
		if ( id != "input.keypad" && id != "input.button" )
		{
			check.Near( nominal * factor, model.Bounds.Size * preview.Scale, 0.05f, label + " exact visible dimensions" );
			check.Near( model.Bounds.Center, box.Center, 0.01f, label + " collider follows the authored model centre" );
		}
		if ( id != "display.monitor" ) return;

		var picture = CircuitMonitorView.Fit( root.WorldTransform, reference.Scale, look.Size, model.Bounds.Center );
		// The glass sits above the name tag and is 40 by 21.4, so the 16:9 picture is 21 high.
		check.Near( front + root.WorldRotation.Forward * (0.06f * factor) + root.WorldRotation.Up * (CircuitTvSize.GlassUp * factor),
			picture.Position, 0.01f, label + " picture clears the front and stays centred in the glass" );
		check.Near( Vector3.One * (7f / 3f * factor), picture.Scale, 0.005f, label + " fitted screen scale" );
		check.Near( root.WorldRotation.Forward, picture.Rotation.Forward, 0.001f, label + " picture follows the outward axis" );
		check.Near( root.WorldRotation.Up, picture.Rotation.Up, 0.001f, label + " picture follows the housing roll" );
		var visibleFace = new Vector3( 0, CircuitMonitorView.FeedWidth * picture.Scale.y / 20f,
			CircuitMonitorView.FeedHeight * picture.Scale.z / 20f );
		check.Near( new Vector3( 0, 112f / 3f, 21f ) * factor, visibleFace, 0.05f, label + " visible face fits inside the glass" );
	}
}
