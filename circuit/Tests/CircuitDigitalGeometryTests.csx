/// <summary>Check the backing and pixel transforms against the rendered housing.</summary>
public static class CircuitDigitalGeometryTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var plane = Model.Plane;
		check.True( plane is not null && !plane.IsError, "the overlay plane is available" );
		if ( plane is null || plane.IsError ) return check.Result();
		var rotations = new[] { Rotation.Identity, Rotation.FromYaw( 90 ), Rotation.FromPitch( -90 ),
			Rotation.FromYaw( 37 ) * Rotation.FromPitch( 24 ) * Rotation.FromRoll( 63 ) };
		var look = CircuitLooks.Find( "display.digital_screen" );
		var model = look?.Model();
		if ( model is null || model.IsError || model.Name != "circuit/field/monitor.vmdl" || !look.Field )
			return "Digital geometry requires the authored field monitor";
		check.Near( new Vector3( 1.5f, 41f, 23.5f ), model.Bounds.Size, 0.001f, "authored monitor envelope" );
		foreach ( var rotation in rotations )
		{
			var surface = new Transform( new Vector3( 13, -21, 34 ), rotation );
			var body = CircuitLooks.Place( surface, look );
			var center = new Transform( body.PointToWorld( model.Bounds.Center ), body.Rotation );
			var front = surface.Position + rotation.Forward * look.Size.y;
			foreach ( var width in new[] { 8f, 48f, 256f } )
			{
				var face = CircuitDigitalScreen.FacePlane( center, look.Size.y * 0.5f, width, plane );
				Overlay( check, plane, rotation, front, face, width, "unclipped face helper width " + width );
			}
		}

		Housing( check, plane, look, rotations );
		InvalidGeometry( check, model, plane );
		return check.Result();
	}

	static void InvalidGeometry( CircuitCheck check, Model housing, Model plane )
	{
		var pose = new Transform( Vector3.Zero, Rotation.Identity );
		var missing = CircuitLooks.Model( "circuit/field/missing_monitor_fn.vmdl" );
		check.True( missing is null && !CircuitField.Available( "missing_monitor_fn" ), "missing model yields no replacement" );
		check.Equal( Vector3.Zero, CircuitDigitalScreen.Backing( pose, missing, 48f, plane ).Scale, "no backing on a missing asset" );
		check.Equal( Vector3.Zero, CircuitDigitalScreen.Backing( pose, null, 48f, plane ).Scale, "missing housing is rejected" );
		check.Equal( Vector3.Zero, CircuitDigitalScreen.Backing( pose, housing, 48f, null ).Scale, "missing plane is rejected" );
		check.Equal( Vector3.Zero, CircuitDigitalScreen.Backing( pose, plane, 48f, plane ).Scale, "unrelated mesh cannot display pixels" );
		foreach ( var width in new[] { 7f, 257f, float.NaN, float.PositiveInfinity } )
			check.Equal( Vector3.Zero, CircuitDigitalScreen.Backing( pose, housing, width, plane ).Scale, "invalid width is rejected: " + width );
		foreach ( var scale in new[] { new Vector3( 0, 1, 1 ), new Vector3( 1, -1, 1 ), new Vector3( 1, 1, float.NaN ) } )
		{
			var bad = new Transform( Vector3.Zero, Rotation.Identity, scale );
			check.Equal( Vector3.Zero, CircuitDigitalScreen.Backing( bad, housing, 48f, plane ).Scale, "invalid scale is rejected: " + scale );
		}
		var nonfinite = new Transform( new Vector3( float.PositiveInfinity, 0, 0 ), Rotation.Identity );
		check.Equal( Vector3.Zero, CircuitDigitalScreen.Backing( nonfinite, housing, 48f, plane ).Scale, "nonfinite position is rejected" );
	}

	static void Housing( CircuitCheck check, Model plane, CircuitLookEntry look, Rotation[] rotations )
	{
		var root = new GameObject( false, "circuit_test_digital_geometry" );
		try
		{
			var renderer = root.AddComponent<ModelRenderer>();
			renderer.Model = look.Model();
			var housing = renderer.Model;
			if ( housing is null || housing.IsError )
			{
				check.True( false, "digital housing model is invalid" );
				return;
			}
			var screen = root.AddComponent<CircuitDigitalScreen>();
			screen.CatalogId = look.Id;
			const string picture = "/wCW";
			screen.Picture = picture;
			var bounds = housing.Bounds;
			foreach ( var rotation in rotations )
			{
				var surface = new Transform( new Vector3( 13, -21, 34 ), rotation );
				var baseScale = CircuitLooks.Place( surface, look ).Scale;
				check.Near( Vector3.One, baseScale, 0.001f, "field model uses native dimensions" );
				// Resize the same housing repeatedly, including a return to its original factor.
				foreach ( var factor in new[] { 1f, 0.5f, 2f, 1f } )
				{
					root.WorldTransform = CircuitTvSize.Place( surface, look, factor );
					var body = root.WorldTransform;
					check.Near( baseScale * factor, body.Scale, 0.001f, $"{look.Id} housing resized to {factor}x" );
					var front = body.PointToWorld( new Vector3( bounds.Maxs.x,
						(bounds.Mins.y + bounds.Maxs.y) * 0.5f, (bounds.Mins.z + bounds.Maxs.z) * 0.5f + 0.55f ) );
					foreach ( var requested in new[] { 8f, 48f, 256f } )
					{
						screen.Width = requested;
						var label = $"field {factor}x width {requested}";
						var backing = CircuitDigitalScreen.Backing( body, housing, screen.Width, plane );
						check.True( backing.Scale.x > 0f, label + " resolves a backing plane" );
						if ( !(backing.Scale.x > 0f) ) continue;
						var actualWidth = backing.Scale.x * Math.Max( 1f, plane.Bounds.Size.x );
						var clearGlass = (bounds.Maxs.z - bounds.Mins.z) - 2.5f;
						var expectedWidth = Math.Min( requested, clearGlass ) * factor;
						check.Near( expectedWidth, actualWidth, 0.001f, label + " effective world width" );
						check.Equal( requested, screen.Width, label + " preserves independent Width" );
						check.Equal( picture, screen.Picture, label + " preserves existing pixel snapshot" );
						Overlay( check, plane, rotation, front, backing, expectedWidth, label );
					}
				}
			}
		}
		finally { root.Destroy(); }
	}

	static void Overlay( CircuitCheck check, Model plane, Rotation rotation, Vector3 front, Transform face, float width, string label )
	{
		check.Near( rotation.Forward, face.Rotation.Up, 0.001f, label + " plane normal points out of the surface" );
		check.Near( front + rotation.Forward * 0.25f, face.Position, 0.001f, label + " backing clears the housing front" );
		var size = plane.Bounds.Size * face.Scale;
		check.Near( width, size.x, 0.001f, label + " face height" );
		check.Near( width, size.y, 0.001f, label + " face width" );
		var viewer = Rotation.LookAt( -rotation.Forward, rotation.Up );
		foreach ( var side in new[] { 1, 16, 32 } )
		{
			var grid = CircuitDigitalScreen.PixelGrid( face, width, side );
			var pitch = width / side;
			var extent = (side - 1) * pitch;
			var centre = front + rotation.Forward * 0.5f;
			var corner = (viewer.Up - viewer.Right) * (extent * 0.5f);
			var pixel = grid.Scale * plane.Bounds.Size;
			check.Near( pitch, pixel.x, 0.001f, label + " pixel height matches row spacing" );
			check.Near( pitch, pixel.y, 0.001f, label + " pixel width matches column spacing" );
			check.Near( centre + corner, grid.Position, 0.001f, label + " first pixel is at viewer top left" );
			check.Near( viewer.Right, grid.Rotation.Right, 0.001f, label + " columns advance to viewer right" );
			check.Near( rotation.Up, grid.Rotation.Up, 0.001f, label + " rows descend along the rotated screen" );
			check.Near( centre - corner, grid.Position + (grid.Rotation.Right - grid.Rotation.Up) * extent,
				0.001f, label + " last pixel is at viewer bottom right" );
		}
	}
}
