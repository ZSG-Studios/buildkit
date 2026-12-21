/// <summary>All links end at the transformed mesh centre, including TVs and generated pieces.</summary>
public static class CircuitWireBezelTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var root = new GameObject( false, "wire_test_screen_centre" );
		var block = new GameObject( false, "wire_test_generated_centre" );
		try
		{
			var surface = new Transform( new Vector3( 35, 70, 120 ), Rotation.LookAt( new Vector3( 3, 4, 1 ).Normal ) );
			var look = CircuitLooks.Find( "display.monitor" );
			if ( look is null || look.ModelPath != "circuit/field/monitor.vmdl" ) return "official TV housing unavailable";
			var monitor = look.Model();
			if ( monitor is null || monitor.IsError ) return "invalid TV model";
			var renderer = root.AddComponent<ModelRenderer>();
			renderer.Model = monitor;
			var normal = CircuitLooks.Place( surface, look );
			foreach ( var factor in new float[] { 0.5f, 1f, 2f, 3f } )
			{
				// The 3x case is a saved world transform, outside the current placement range.
				root.WorldTransform = factor == 3f
					? new Transform( surface.Position + (normal.Position - surface.Position) * factor, normal.Rotation, normal.Scale * factor )
					: CircuitTvSize.Place( surface, look, factor );
				check.Near( surface.Position + surface.Rotation.Forward * (0.75f * factor),
					CircuitWireDrawer.Center( root ), 0.002f, "TV housing centre at each scale" );
			}

			var pad = CircuitLooks.Find( "input.keypad" );
			if ( pad is null || pad.ModelPath != "circuit/field/keypad.vmdl" ) return "official keypad housing unavailable";
			var keypad = pad.Model();
			if ( keypad is null || keypad.IsError ) return "invalid keypad model";
			renderer.Model = keypad;
			var pivot = keypad.Bounds.Center;
			root.WorldTransform = CircuitField.Place( surface, pad );
			check.Near( Vector3.One, root.WorldScale, 0.001f, "authored keypad scale" );
			check.Near( surface.Position + surface.Rotation * (Vector3.Forward * 0.82f + pivot),
				CircuitWireDrawer.Center( root ), 0.002f, "keypad wire centre at actual mount" );
			root.WorldTransform = new Transform( surface.Position, surface.Rotation, new Vector3( 0.5f, 1.25f, 2f ) );
			var offset = surface.Rotation * (pivot * root.WorldScale);
			check.True( offset.Length > 1f, "scaled keypad mesh centre differs from the root pivot" );
			check.Near( surface.Position + offset, CircuitWireDrawer.Center( root ), 0.002f, "rotated and scaled mesh" );
			root.WorldPosition += Vector3.Right * 20;
			check.Near( root.WorldPosition + offset, CircuitWireDrawer.Center( root ), 0.002f, "moved endpoint updates immediately" );

			block.WorldTransform = surface;
			var piece = block.AddComponent<BuilderProp>();
			piece.Shape = BuilderCatalog.Shape.Box;
			piece.Size = new Vector3( 8, 48, 96 );
			piece.Renderer = block.AddComponent<ModelRenderer>();
			piece.Collider = block.AddComponent<ModelCollider>();
			piece.Rebuild();
			block.Enabled = true;
			var model = piece.Renderer.Model;
			if ( model is null || model.IsError ) return "generated mesh unavailable";
			check.Near( block.WorldTransform.PointToWorld( model.Bounds.Center ), CircuitWireDrawer.Center( block ),
				0.002f, "generated model centre" );
		}
		finally
		{
			root.DestroyImmediate();
			block.DestroyImmediate();
		}
		return check.Result();
	}
}
