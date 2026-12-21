/// <summary>Hardware selection, physical key placement and rejection of unconnected control signals.</summary>
public static class CircuitDoorDeviceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		check.Equal( "push", CircuitDoorAccessServer.Verb( "bare", false, false, false ), "Use pushes" );
		check.Equal( "pull", CircuitDoorAccessServer.Verb( "bare", true, false, false ), "crouch and Use pulls" );
		check.Equal( "close", CircuitDoorAccessServer.Verb( "bare", true, true, false ), "Use closes an open slab" );
		check.Equal( "open", CircuitDoorAccessServer.Verb( "handle", true, false, false ), "handle cannot request a lock" );
		check.Equal( "lock", CircuitDoorAccessServer.Verb( "key", true, false, false ), "key lock" );
		check.Equal( "unlock", CircuitDoorAccessServer.Verb( "key", true, false, true ), "locked door requests unlock directly" );
		check.Equal( "use", CircuitDoorAccessServer.Verb( "smart", false, false, false ), "smart control delegates use" );
		check.Equal( "unlock", CircuitDoorAccessServer.Verb( "smart", true, false, true ), "smart owner unlock" );
		check.Equal( "", CircuitDoorAccessServer.Verb( "keypad", false, false, false ), "no ordinary Use bypass for PIN" );
		check.Equal( "", CircuitDoorAccessServer.Verb( "unknown", false, false, false ), "unknown hardware refused" );
		var rig = new CircuitTestRig();
		try
		{
			var scene = Game.ActiveScene;
			var camera = scene?.Camera;
			if ( !camera.IsValid() ) return "door device test requires the test scene camera";
			if ( scene.GetAllObjects( true ).Any( x => x.Active && !x.IsDestroyed && x.Name == "circuit_keypad_face" ) )
				return "door device test requires no other active keypad faces";
			var root = rig.Object( "door_device_fixture", camera.WorldPosition + camera.WorldRotation.Forward * 64f );
			root.WorldRotation = Rotation.FromYaw( 37f );
			var box = root.AddComponent<BoxCollider>();
			box.Scale = new Vector3( 4, 56, 96 );
			var device = root.AddComponent<CircuitDoorDevice>();
			device.Configure( "keypad", 600f, -600f, -1 );
			check.Equal( "control.door", device.CatalogId, "attachment identity" );
			check.True( device.Height == 512f && device.Offset == -512f && device.Side == -1, "bounded mount settings" );
			foreach ( var scale in new[] { Vector3.One, new Vector3( 1.5f, 0.75f, 1.25f ) } )
			foreach ( var side in new[] { -1, 1 } )
			{
				root.WorldScale = scale;
				device.Configure( "keypad", 3f, -4f, side );
				var pose = CircuitDoorMount.Pose( root, 3f, -4f, side, "keypad" );
				var face = device.KeypadFace();
				check.Near( pose.Position + pose.Rotation.Forward * 1.47f, face.Position, 0.001f, "keypad cap base" );
				check.Near( new Vector3( 0.34f, 7f, 10f ), face.Scale, 0.001f, "physical keypad envelope" );
				check.Near( root.WorldRotation.Forward * side, face.Rotation.Forward, 0.001f, "outward keypad" );
				check.Near( root.WorldRotation.Up, face.Rotation.Up, 0.001f, "upright keypad" );
				try
				{
					CircuitKeypadFace.UpdateFace( device, -1, "", face );
					var holder = scene.GetAllObjects( true ).FirstOrDefault( x => x.Active && !x.IsDestroyed &&
						x.Name == "circuit_keypad_face" && x.WorldPosition.Distance( face.Position ) < 0.01f );
					if ( !holder.IsValid() || !CircuitKeypadFace.IsDetailed( device ) ) return "missing detailed door face";
					var caps = holder.Children.Select( x => x.GetComponent<ModelRenderer>( true ) )
						.Where( cap => cap.IsValid() && cap.Active ).ToList();
					check.Equal( 14, caps.Count, "fourteen physical keys, no display cap" );
					var seen = new HashSet<int>();
					foreach ( var cap in caps )
					{
						var model = cap.Model;
						if ( model is null || model.IsError ) return "invalid door key model";
						var bounds = model.Bounds;
						var top = cap.GameObject.WorldTransform.PointToWorld( bounds.Center + Vector3.Forward * (bounds.Size.x * 0.5f) );
						var ray = new Ray( top + pose.Rotation.Forward * 30f, -pose.Rotation.Forward );
						var key = CircuitKeypadLayout.PickFace( face, ray, true );
						if ( key < 0 || key >= 14 || !seen.Add( key ) ) return "unpickable or duplicate door key " + key;
						check.Equal( key >= 12 ? "circuit/field/key_wide.vmdl" : "circuit/field/key.vmdl", model.Name, "key mesh " + key );
						var index = key == 0 ? 10 : key == 10 ? 9 : key == 11 ? 11 : key - 1;
						var across = key >= 12 ? (key - 12.5f) * 3.03f : (index % 3 - 1) * 2.02f;
						var height = key >= 12 ? -3.448f : 2.168f - (index / 3) * 1.404f;
						check.Near( pose.PointToWorld( new Vector3( 1.81f, across, height ) ), top, 0.01f, "rendered key " + key );
						check.Near( new Vector3( 0.34f, key >= 12 ? 2.81f : 1.8f, 1.184f ),
							bounds.Size * cap.GameObject.WorldScale, 0.01f, "real key size " + key );
					}
					for ( var key = 0; key < 14; key++ ) check.True( seen.Contains( key ), "door keypad cap " + key );
				}
				finally { CircuitKeypadFace.Release( device ); }
			}
			device.Configure( "smart", 0, 0, 1 );
			foreach ( var port in new[] { "Open", "Close", "Lock", "Unlock" } )
			{
				rig.Feed( device, port, true );
				check.True( CircuitTestRig.Bool( device, "Denied" ), port + " requires a live authorized source" );
				device.RunThink( 0.25f );
				device.RunEvaluate();
				device.RunThink( 0.25f );
				check.True( !CircuitTestRig.Bool( device, "Denied" ), "held signal does not replay " + port );
				rig.Feed( device, port, false );
			}
			check.True( !CircuitTestRig.Bool( device, "IsOpen" ), "rejected inputs leave the door closed" );
			check.True( CircuitTestRig.Bool( device, "Locked" ) == CircuitDoorApi.Locked( root ), "host lock state" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
