/// <summary>Move the attachment point without input, inventory or world physics.</summary>
public static class AccessFobTests
{
	public static string Run()
	{
		var rig = new GameObject( true, "access_fob_test" );
		var fob = new AccessFob();
		var spare = new AccessFob { Spare = true };
		var check = new AccessFixtureCheck();
		try
		{
			var body = rig.AddComponent<ModelRenderer>();
			var tag = new GameObject( rig, true, "access_keys_fob" );
			var renderer = tag.AddComponent<ModelRenderer>();
			tag.LocalPosition = Vector3.Up;
			var silver = new GameObject( rig, true, "access_keys_spare" );
			silver.AddComponent<ModelRenderer>();
			silver.LocalPosition = Vector3.Right;
			spare.Step( rig, 1 );
			fob.Step( rig, 1 );
			rig.WorldPosition += Vector3.Forward;
			fob.Step( rig, 1.016 );
			spare.Step( rig, 1.016 );
			var lag = (silver.LocalRotation * Vector3.Down).x;
			check.True( lag < -0.01f && lag >= -0.051f &&
				silver.LocalRotation != tag.LocalRotation && silver.LocalPosition == Vector3.Right, "the spare swings on its own pivot" );
			check.True( (tag.LocalRotation * Vector3.Down).x < -0.01f, "the fob lags a moving grip" );
			// When the grip stops, the spare rebounds away from its inward stop.
			spare.Step( rig, 1.032 );
			check.True( (silver.LocalRotation * Vector3.Down).x > 0.01f, "the spare rebounds when the grip stops" );
			for ( var i = 2; i <= 120; i++ )
			{
				rig.WorldPosition += (i % 2 == 0 ? 1f : -1f) * Vector3.Forward;
				rig.WorldRotation = Rotation.From( i * 3f, i * 2f, 0 );
				fob.Step( rig, 1 + i * 0.016 );
				spare.Step( rig, 1 + i * 0.016 );
				var key = silver.LocalRotation * Vector3.Down;
				if ( !float.IsFinite( key.x ) || !float.IsFinite( key.z ) || key.x < -0.051f ||
					Vector3.Dot( key, Vector3.Down ) < 0.927f || silver.LocalPosition != Vector3.Right )
					return "spare detached or exceeded swing stop";
				var swing = tag.LocalRotation * Vector3.Down;
				if ( !float.IsFinite( swing.x ) || !float.IsFinite( swing.z ) || swing.x > 0.051f ||
					Vector3.Dot( swing, Vector3.Down ) < 0.927f || tag.LocalPosition != Vector3.Up )
					return "fob detached or exceeded swing stop";
			}
			rig.WorldRotation = Rotation.Identity;
			for ( var i = 121; i <= 300; i++ ) fob.Step( rig, 1 + i * 0.016 );
			check.True( (tag.LocalRotation * Vector3.Down).z < -0.999f, "stationary fob settles" );
			body.Enabled = false;
			fob.Step( rig, 6 );
			check.True( !renderer.Enabled, "hidden grip hides tag" );
			body.Enabled = true;
			fob.Step( rig, 7 );
			check.True( renderer.Enabled && tag.LocalRotation == Rotation.Identity, "reappearance clears momentum" );
			fob.Reset();
			check.True( tag.LocalRotation == Rotation.Identity, "holster restores neutral orientation" );
			return check.Result();
		}
		finally
		{
			spare.Reset();
			fob.Reset();
			rig.DestroyImmediate();
		}
	}
}
