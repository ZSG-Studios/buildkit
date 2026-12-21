/// <summary>Mounting follows the physical slab. Nothing is attached to the source for preview.</summary>
public static class CircuitDoorMountTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var root = rig.Object( "door_mount", new Vector3( 20, 40, 7500 ) );
			check.True( CircuitDoorMount.Pose( root, 0, 0, 1 ).Scale.x == 0, "missing geometry" );
			var box = root.AddComponent<BoxCollider>();
			box.Scale = new Vector3( 4, 40, 96 );
			box.Center = new Vector3( 0, -20, 48 );
			root.WorldRotation = Rotation.FromYaw( 53 );
			var t = root.WorldTransform;
			var front = CircuitDoorMount.Pose( root, 0, 0, 1 );
			var back = CircuitDoorMount.Pose( root, 0, 0, -1 );
			check.Near( t.PointToWorld( new Vector3( 2, -32, 38 ) ), front.Position, 0.01f, "opposite hinge at grip height" );
			check.Near( front.Position - t.Rotation.Forward * 4f, back.Position, 0.01f, "same edge on back" );
			check.Near( -t.Rotation.Forward, back.Rotation.Forward, 0.001f, "back normal" );
			check.Near( Vector3.Up, back.Rotation.Up, 0.001f, "upright" );
			var moved = CircuitDoorMount.Pose( root, 0.125f, 5f, 1 );
			check.Near( t.PointToWorld( new Vector3( 2, -27, 38.125f ) ), moved.Position, 0.01f, "fine adjustments" );
			var limit = CircuitDoorMount.Pose( root, 512f, -512f, 1, "keypad" );
			check.Near( t.PointToWorld( new Vector3( 2, -36.5f, 91 ) ), limit.Position, 0.01f, "keypad margins" );
			check.True( CircuitDoorMount.Pose( root, float.NaN, 0, 1 ).Scale.x == 0, "malformed setting" );

			box.Scale = new Vector3( 80, 8, 52 );
			box.Center = Vector3.Zero;
			root.WorldTransform = new Transform( t.Position, Rotation.Identity, new Vector3( 0.5f, 0.25f, 1f ) );
			var narrow = CircuitDoorMount.Pose( root, 0, 0, 1 );
			check.Near( t.Position + new Vector3( -12, 1, 0 ), narrow.Position, 0.01f, "scaled Y thickness and short panel" );
			box.Scale = new Vector3( 80, 256, 2 );
			root.WorldRotation = Rotation.FromPitch( 90 );
			var tilted = CircuitDoorMount.Pose( root, 0, 0, 1 );
			check.Near( root.WorldRotation.Up, tilted.Rotation.Forward, 0.001f, "rotated thin Z" );
			check.Near( Vector3.Up, tilted.Rotation.Up, 0.001f, "rotated local X kept upright" );
			check.True( CircuitDoorMount.ModelFor( "bare" ) is null, "bare keeps original slab" );
			foreach ( var name in new[] { "handle", "key", "keypad", "smart" } )
			{
				var model = CircuitDoorMount.ModelFor( name );
				check.True( model is not null && !model.IsError, "official model " + name );
				check.Equal( "#circuit.door." + name, CircuitDoorMount.Title( name ), "label " + name );
				var pad = name == "keypad";
				check.Equal( pad ? 2 : 1, CircuitDoorMount.Parts( name ), "authored part count " + name );
				var size = name == "handle" ? new Vector3( 2.6f, 6, 6 ) :
					name == "key" ? new Vector3( 1.3f, 3, 6 ) : new Vector3( 1.9f, 5, 9 );
				for ( var i = 0; i < CircuitDoorMount.Parts( name ); i++ )
				{
					var part = CircuitDoorMount.PartModel( name, i );
					if ( part is null || part.IsError ) return "missing " + name + " part " + i;
					var slug = pad ? (i == 0 ? "keypad" : "key_idle") : "door_" + name;
					check.Equal( "circuit/field/" + slug + ".vmdl", part.Name, "official mesh " + slug );
					if ( i == 0 ) check.True( part == model, "primary part matches the preview " + name );
					foreach ( var pose in new[] { front, back, narrow, tilted } )
					{
						var placed = CircuitDoorMount.PartPose( pose, name, part, i );
						check.True( placed.Scale.x > 0 && CircuitPlacement.IsFinite( placed.Position ), "visible " + slug );
						check.Near( pose.Rotation.Forward, placed.Rotation.Forward, 0.001f, "outward " + slug );
						check.Near( pose.Rotation.Up, placed.Rotation.Up, 0.001f, "upright " + slug );
						if ( pad )
						{
							check.Near( pose.Position + pose.Rotation.Forward * 0.82f, placed.Position, 0.01f, "shared mounting pivot " + slug );
							check.Near( Vector3.One, placed.Scale, 0.001f, "keypad scale independent of slab " + slug );
							if ( i == 0 )
							{
								// The casting rests on the contact plane. Its rear conduit extends into the slab.
								check.Near( pose.Position, placed.PointToWorld( new Vector3( -0.82f, 0, 0 ) ), 0.01f, "keypad casting flush" );
								var look = CircuitLooks.Find( "input.keypad" );
								if ( look is null || look.Model() != part ) return "keypad housing differs from mounted device";
								check.Near( new Vector3( 1.81f, 7, 10 ), CircuitField.ColliderSize( look ) * placed.Scale, 0.01f, "physical keypad envelope" );
							}
							continue;
						}
						check.Near( pose.Position, placed.Position, 0.01f, "hardware pivot on slab " + name );
						check.Near( Vector3.One, placed.Scale, 0.001f, "hardware authored scale " + name );
						check.Near( size, part.Bounds.Size, 0.01f, "physical dimensions " + name );
						check.Near( new Vector3( size.x * 0.5f, 0, 0 ), part.Bounds.Center, 0.01f, "back at X zero " + name );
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
