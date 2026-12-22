/// <summary>Hardware selection, physical key placement and rejection of unconnected control signals.</summary>
public static class CircuitDoorDeviceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		check.Equal( "open", CircuitDoorAccessServer.Verb( "key", false, false, false ), "mechanical handle opens the unlocked leaf" );
		check.Equal( "close", CircuitDoorAccessServer.Verb( "key", false, true, false ), "mechanical handle closes the opened leaf" );
		check.Equal( "lock", CircuitDoorAccessServer.Verb( "key", true, false, false ), "mechanical lock" );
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
			device.Configure( "keypad" );
			check.Equal( "control.door", device.CatalogId, "attachment identity" );
			check.Equal( "keypad", device.Hardware, "fixed keypad assembly" );
			foreach ( var scale in new[] { Vector3.One, new Vector3( 1.5f, 0.75f, 1.25f ) } )
			foreach ( var back in new[] { false, true } )
			{
				root.WorldScale = scale;
				var pose = back ? CircuitDoorMount.BackPose( root, "keypad" ) : CircuitDoorMount.Pose( root, "keypad" );
				var face = device.KeypadFace( back );
				var opposite = device.KeypadFace( !back );
				var side = back ? "back" : "front";
				check.True( face.Scale.x > 0f, "keypad face resolves on the installed assembly" );
				check.Near( new Vector3( 0.34f, 4.76f, 6.8f ) * .9f, face.Scale, 0.001f, "physical keypad envelope" );
				check.Near( pose.Rotation.Forward, face.Rotation.Forward, 0.001f, side + " outward keypad" );
				check.Near( -opposite.Rotation.Forward, face.Rotation.Forward, 0.001f, side + " keypad faces away from the other side" );
				check.Near( root.WorldRotation.Up, face.Rotation.Up, 0.001f, "upright keypad" );
				// Move across a column gap, a row gap and the display on the way to SET.
				var entry = new CircuitKeypadInput();
				foreach ( var n in new[] { 0, 7, 3, 1 } ) entry.Tap( n, true, 0 );
				foreach ( var local in new[] { new Vector3( 1, -1.01f / 7f, .2168f ),
					new Vector3( 1, 0, .1466f ), new Vector3( 1, 0, .368f ) } )
				{
					var gap = new Ray( face.PointToWorld( local ) + face.Rotation.Forward * 36, -face.Rotation.Forward );
					var surface = CircuitKeypadLayout.PickSurface( face, gap, true );
					check.Equal( -1, surface, side + " gap stays on keypad" );
					check.Equal( -1, CircuitKeypadLayout.PickFace( face, gap, true ), "no button in gap" );
					entry.Refresh( surface != -2, 1 );
					check.Equal( "****", entry.Mask, "entry survives movement" );
				}
				check.Equal( 10731, entry.Tap( 12, true, 2 ), side + " SET accepts entry after gaps" );
				entry.Tap( 4, true, 3 );
				var outside = new Ray( face.PointToWorld( new Vector3( 1, .55f, 0 ) ) + face.Rotation.Forward * 36, -face.Rotation.Forward );
				entry.Refresh( CircuitKeypadLayout.PickSurface( face, outside, true ) != -2, 4 );
				check.Equal( "", entry.Mask, side + " entry clears outside keypad" );
				try
				{
					CircuitKeypadFace.UpdateFace( device, -1, "", face );
					var holder = scene.GetAllObjects( true ).FirstOrDefault( x => x.Active && !x.IsDestroyed &&
						x.Name == "circuit_keypad_face" && x.WorldPosition.Distance( face.Position ) < 0.01f );
					if ( !holder.IsValid() || !CircuitKeypadFace.IsDetailed( device ) ) return "missing detailed " + side + " door face";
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
						if ( key < 0 || key >= 14 || !seen.Add( key ) ) return side + " unpickable or duplicate door key " + key;
						check.Equal( -1, CircuitKeypadLayout.PickFace( opposite, ray, true ),
							side + " ray must not resolve a key on the opposite face" );
						check.Equal( key >= 12 ? "circuit/field/key_wide.vmdl" : "circuit/field/key.vmdl", model.Name, "key mesh " + key );
						var index = key == 0 ? 10 : key == 10 ? 9 : key == 11 ? 11 : key - 1;
						var across = key >= 12 ? (key - 12.5f) * 3.03f : (index % 3 - 1) * 2.02f;
						var height = key >= 12 ? -3.448f : 2.168f - (index / 3) * 1.404f;
						check.Near( face.PointToWorld( new Vector3( 1f, across / 7f, height / 10f ) ), top, 0.01f, "rendered key " + key );
						check.Near( new Vector3( 0.34f, key >= 12 ? 2.81f : 1.8f, 1.184f ) * new Vector3( 1f, .68f, .68f ) * .9f,
							bounds.Size * cap.GameObject.WorldScale, 0.01f, "real key size " + key );
					}
					for ( var key = 0; key < 14; key++ ) check.True( seen.Contains( key ), side + " door keypad cap " + key );
				}
				finally { CircuitKeypadFace.Release( device ); }
			}
			check.Equal( 5, device.UnlockSeconds, "default unlock period" );
			device.Configure( "keypad", 0, 1 );
			check.Equal( 1, device.UnlockSeconds, "minimum unlock period" );
			device.Configure( "smart", 0, 60 );
			device.Configure( "keypad", 0, 0 );
			device.Configure( "keypad", 0, 61 );
			check.Equal( 60, device.UnlockSeconds, "invalid settings preserve maximum period" );
			check.Equal( "smart", device.Hardware, "invalid settings preserve hardware" );
			foreach ( var pose in new[] { CircuitDoorMount.Pose( root, "smart" ), CircuitDoorMount.BackPose( root, "smart" ) } )
			{
				var reader = new Ray( pose.PointToWorld( new Vector3( 36, 0, 5.08f ) ), -pose.Rotation.Forward );
				var lever = new Ray( pose.Position + pose.Rotation.Forward * 36, -pose.Rotation.Forward );
				check.True( CircuitDoorDevice.HitsReader( pose, reader ), "smart reader hit" );
				check.True( !CircuitDoorDevice.HitsReader( pose, lever ), "lever does not request access" );
			}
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
