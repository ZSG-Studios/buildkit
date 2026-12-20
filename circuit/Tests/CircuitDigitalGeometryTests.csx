/// <summary>Check the actual overlay transforms from the front, independent of picture data.</summary>
public static class CircuitDigitalGeometryTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var plane = Model.Plane;
		check.True( plane is not null && !plane.IsError, "the overlay plane is available" );
		if ( plane is null || plane.IsError ) return check.Result();

		var look = CircuitLooks.Find( "display.digital_screen" );
		foreach ( var rotation in new[] { Rotation.Identity, Rotation.FromYaw( 90 ), Rotation.FromPitch( -90 ),
			Rotation.FromYaw( 37 ) * Rotation.FromPitch( 24 ) * Rotation.FromRoll( 63 ) } )
		{
			var surface = new Transform( new Vector3( 13, -21, 34 ), rotation );
			var body = CircuitLooks.Place( surface, look );
			var front = surface.Position + rotation.Forward * look.Size.y;
			var viewer = Rotation.LookAt( -rotation.Forward, rotation.Up );
			foreach ( var width in new[] { 8f, 48f, 256f } )
			{
				var face = CircuitDigitalScreen.FacePlane( body, look.Size.y * 0.5f, width, plane );
				check.Near( rotation.Forward, face.Rotation.Up, 0.001f, "plane normal points out of the surface" );
				check.Near( front + rotation.Forward * 0.25f, face.Position, 0.001f, "backing clears the body" );
				var size = plane.Bounds.Size * face.Scale;
				check.Near( width, size.x, 0.001f, "face height" );
				check.Near( width, size.y, 0.001f, "face width" );

				foreach ( var side in new[] { 1, 16, 32 } )
				{
					var grid = CircuitDigitalScreen.PixelGrid( face, width, side );
					var pitch = width / side;
					var extent = (side - 1) * pitch;
					var centre = front + rotation.Forward * 0.5f;
					var corner = (viewer.Up - viewer.Right) * (extent * 0.5f);
					var pixel = grid.Scale * plane.Bounds.Size;
					check.Near( pitch, pixel.x, 0.001f, "pixel height matches row spacing" );
					check.Near( pitch, pixel.y, 0.001f, "pixel width matches column spacing" );
					check.Near( centre + corner, grid.Position, 0.001f, "first pixel is at viewer top left" );
					check.Near( viewer.Right, grid.Rotation.Right, 0.001f, "columns advance to viewer right" );
					check.Near( rotation.Up, grid.Rotation.Up, 0.001f, "rows descend along the rotated screen" );
					check.Near( centre - corner, grid.Position + (grid.Rotation.Right - grid.Rotation.Up) * extent,
						0.001f, "last pixel is at viewer bottom right" );
				}
			}
		}
		return check.Result();
	}
}
