/// <summary>All four finishes must retain the original fit and load distinct authored resources.</summary>
public static class CircuitDistrictTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		check.True( CircuitLooks.Find( "chip", -1 ) is null && CircuitLooks.Find( "chip", 4 ) is null, "invalid styles refused" );
		check.True( CircuitField.PathFor( "control.fading_door" ) is null, "fade keeps prop body" );
		var root = new GameObject( false, "district_model_test" );
		root.NetworkMode = NetworkMode.Never;
		try
		{
			var renderer = root.AddComponent<ModelRenderer>();
			foreach ( var row in CircuitCatalog.All().Where( any => !any.IsExtension ).ToList() )
			{
				if ( row.Id == "control.fading_door" ) continue;
				var original = CircuitLooks.Find( row.Id );
				if ( original is null ) { check.True( false, row.Id + " original" ); continue; }
				for ( var district = 1; district <= 3; district++ )
				{
					var label = row.Id + " district " + district;
					var look = CircuitLooks.Find( row.Id, district );
					var model = look?.Model();
					if ( model is null || model.IsError ) { check.True( false, label ); continue; }
					renderer.Model = model;
					check.True( model != original.Model() && CircuitDistrict.Read( root ) == district &&
						CircuitDistrict.Matches( model, original.ModelPath ), label + " identity" );
					check.Near( original.Model().Bounds.Size, model.Bounds.Size, .005f, label + " size" );
					check.Near( original.Model().Bounds.Center, model.Bounds.Center, .005f, label + " pivot" );
					check.Near( CircuitField.ColliderSize( original ), CircuitField.ColliderSize( look ), .005f, label + " collider" );
					var pose = new Transform( new Vector3( 17, 21, 6 ), Rotation.FromAxis( Vector3.Up, 71f ) );
					var body = CircuitField.Place( pose, look );
					check.True( CircuitPlacer.AttachmentsReady( row.Id ), label + " attachments" );
					if ( row.Id == "input.button" || row.Id == "display.camera" || row.Id == "physics.servo" )
					{
						var offset = row.Id == "physics.servo" ? Vector3.Up * 0.65f :
							row.Id == "input.button" ? Vector3.Forward * 0.84f : new Vector3( 2.40f, 0, 0.4f );
						body = new Transform( body.Position, body.Rotation, 1.5f );
						var part = CircuitPlacer.RestPose( row.Id, body );
						check.Near( body.Position + body.Rotation * (offset * 1.5f), part.Position, .001f, label + " attachment pivot" );
						check.Near( body.Scale, part.Scale, .001f, label + " attachment scale" );
					}
					check.Near( CircuitField.Place( pose, original ).Position, CircuitField.Place( pose, look ).Position, .005f, label + " mount" );
				}
			}
			check.True( CircuitDoorInstall.Valid( "handle" ) && !CircuitDoorInstall.Valid( "bare" ), "a handle fits; bare does not" );
			Fitting( check, "key" );
			Fitting( check, "smart" );
			Fitting( check, "keypad" );
		}
		finally { root.Destroy(); }
		return check.Result();
	}

	static void Fitting( CircuitCheck check, string hardware )
	{
		for ( var district = 0; district <= 3; district++ )
			CheckFitting( check, hardware, district );
		check.True( !CircuitDoorMount.Available( hardware, 4 ), hardware + " invalid finish refused" );
	}

	static void CheckFitting( CircuitCheck check, string hardware, int district )
	{
		var pose = new Transform( new Vector3( 11, 17, 23 ), Rotation.FromAxis( Vector3.Up, 35 ) );
		var count = CircuitDoorMount.Parts( hardware );
		check.Equal( hardware == "keypad" ? 2 : 1, count, hardware + " one casting plus moving keys only" );
		var model = CircuitDoorMount.PartModel( hardware, 0, district );
		var mirrored = CircuitDoorMount.PartModel( hardware, 0, district, true );
		check.True( mirrored is not null && !mirrored.IsError && mirrored != model &&
			mirrored.Bounds.Maxs.y > 4.79f && mirrored.Bounds.Mins.y >= -2.39f, hardware + " reverse lever stays inward" );
		var original = CircuitDoorMount.PartModel( hardware, 0 );
		if ( model is null || model.IsError || original is null || original.IsError )
		{
			check.True( false, hardware + " missing integrated lock and handle" );
			return;
		}
		if ( district != 0 )
		{
			check.True( original != model, hardware + " distinct finish" );
			check.Near( original.Bounds.Size, model.Bounds.Size, .005f, hardware + " casting size" );
			check.Near( original.Bounds.Center, model.Bounds.Center, .005f, hardware + " casting pivot" );
			check.True( CircuitDoorMount.PartPose( pose, hardware, original, 0, district ).Scale.x == 0, hardware + " wrong finish refused" );
		}
		var body = CircuitDoorMount.PartPose( pose, hardware, model, 0, district );
		check.Near( pose.Position, body.Position, .001f, hardware + " integrated pivot" );
		check.True( model.Bounds.Maxs.x >= 3 && model.Bounds.Mins.z < -1.79f && model.Bounds.Maxs.z > 6, hardware + " lever and reader envelope" );
		if ( hardware != "keypad" ) return;
		var keys = CircuitDoorMount.PartPose( pose, hardware, CircuitDoorMount.PartModel( hardware, 1, district ), 1, district );
		check.Near( pose.PointToWorld( new Vector3( .82f, 0, 5.15f ) ), keys.Position, .001f, "keys aligned over lever" );
		check.Near( body.Scale * new Vector3( 1f, .68f, .68f ), keys.Scale, .001f, "key scale" );
	}
}
