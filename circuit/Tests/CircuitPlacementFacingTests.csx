public static class CircuitPlacementFacingTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var root = rig.Object( "facing", new Vector3( 12, 31, 7500 ) );
			root.WorldRotation = Rotation.FromYaw( 37 );
			var contact = new Vector3( 3, 8, 1 );
			foreach ( var yaw in new[] { 0, 90, 180, 270, 37 } )
			{
				var heading = Rotation.FromYaw( yaw );
				foreach ( var normal in new[] { Vector3.Up, -Vector3.Up, new Vector3( 0.2f, 0.3f, 1 ).Normal,
					new Vector3( -0.2f, 0.3f, -1 ).Normal, Vector3.Forward } )
				{
					var wall = normal.z == 0;
					var initial = Rotation.LookAt( normal, wall ? Vector3.Up : Vector3.Forward );
					var raw = new ToolMode.SelectionPoint
					{
						GameObject = root,
						LocalTransform = new Transform( contact, root.WorldRotation.Inverse * initial, 1f )
					};
					var eye = new Angles( normal.z > 0 ? 90 : -90, yaw, 0 ).ToRotation();
					var point = CircuitPlacement.Face( raw, eye );
					var rotation = point.WorldTransform().Rotation;
					check.Near( contact, point.LocalTransform.Position, 0.001f, "contact" );
					check.Near( raw.LocalTransform.Scale, point.LocalTransform.Scale, 0.001f, "scale" );
					check.Near( normal, rotation.Forward, 0.001f, "mount normal" );
					if ( wall ) check.Near( Vector3.Up, rotation.Up, 0.001f, "upright wall" );
					else
					{
						check.True( Vector3.Dot( rotation.Left, heading.Right ) > 0.9f, "read left to right" );
						check.True( Vector3.Dot( rotation.Up, heading.Forward ) * normal.z > 0.8f, "upright face" );
					}
				}
			}
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}
}
