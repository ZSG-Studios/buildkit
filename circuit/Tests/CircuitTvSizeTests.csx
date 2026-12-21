/// <summary>Exercise the host boundary independently of the tool's client-side limits.</summary>
public static class CircuitTvSizeTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var place = new CircuitPlacer( false );
			place.Choose( "display.monitor" );
			check.Equal( 1f, place.TvScale, "default tool size" );
			check.Equal( 1f, new CircuitSpawnRequest().TvScale, "legacy request size" );
			place.TvScale = 2.25f;
			place.ResetSettings();
			check.Equal( 1f, place.TvScale, "reset copied TV size" );
			place.TvScale = 3f;
			place.Choose( "display.camera" );
			check.Equal( 1f, place.TvScale, "size does not follow a different selection" );
			place.Choose( "display.monitor" );
			var surface = new Transform( new Vector3( 213, -107, 64 ), Rotation.LookAt( new Vector3( 3, 4, 2 ).Normal ) );
			var values = new float[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -5, 0.5f, 1, 1.75f, 2, 2.25f, 3, 30 };
			var factors = new float[] { 1, 1, 1, 0.5f, 0.5f, 1, 1.75f, 2, 2, 2, 2 };
			for ( int i = 0; i < values.Length; i++ )
			{
				place.TvScale = values[i];
				check.Equal( factors[i], place.TvScale, "client clamp " + i );
				Placement( rig, check, surface, "display.monitor", values[i], factors[i] );
			}
			Legacy( rig, check, place, surface );
			place.TvScale = 1.5f;
			foreach ( var option in CircuitCatalog.All() )
			{
				if ( !CircuitTvSize.Screen( option.Id ) ) continue;
				place.Choose( option.Id );
				check.Equal( 1.5f, place.TvScale, "keep size on mode change" );
				Placement( rig, check, surface, option.Id, 1.5f, 1.5f );
			}
			Placement( rig, check, surface, "display.camera", 3, 1 );
			Placement( rig, check, surface, "gate.add", 0.5f, 1 );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}

	static void Legacy( CircuitTestRig rig, CircuitCheck check, CircuitPlacer place, Transform surface )
	{
		var tv = rig.Spawn( "display.monitor" );
		var normal = CircuitLooks.Place( surface, CircuitLooks.Find( "display.monitor" ) );
		tv.GameObject.WorldScale = normal.Scale * 3f;
		place.TvScale = CircuitTvSize.Read( tv );
		check.Near( 2f, place.TvScale, 0.001f, "copy prepares an allowed new size" );
		check.Near( 3f, CircuitTvSize.Read( tv ), 0.001f, "old size still readable" );
		check.Near( normal.Scale * 3f, tv.GameObject.WorldScale, 0.001f, "copy preserves original scale" );
		check.Equal( 3f, CircuitTvSize.ClampExisting( 30f ), "existing size remains bounded" );
		check.Equal( 1f, CircuitTvSize.ClampExisting( float.NaN ), "invalid existing size defaults to 1" );
	}

	static void Placement( CircuitTestRig rig, CircuitCheck check, Transform surface, string id, float raw, float expected )
	{
		var look = CircuitLooks.Find( id );
		var normal = CircuitLooks.Place( surface, look );
		var preview = CircuitTvSize.Place( surface, look, raw );
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = id, Surface = surface, TvScale = raw
		} );
		check.True( result.Ok && result.Object.IsValid(), id + " spawn " + result.Reason );
		if ( !result.Object.IsValid() ) return;
		var go = rig.Keep( result.Object );
		var box = go.Components.Get<BoxCollider>( FindMode.EverythingInSelf );
		var part = go.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		check.True( part.IsValid() && box.IsValid(), id + " placed components" );
		if ( !part.IsValid() || !box.IsValid() ) return;
		check.Near( normal.Scale * expected, go.WorldScale, 0.001f, id + " uniform multiplier" );
		check.Near( preview.Position, go.WorldPosition, 0.001f, id + " preview pivot" );
		check.Near( preview.Scale, go.WorldScale, 0.001f, id + " preview scale" );
		check.Near( preview.Rotation.Forward, go.WorldRotation.Forward, 0.001f, id + " preview rotation" );
		check.Near( expected, CircuitTvSize.Read( part ), 0.001f, id + " copy size" );
		if ( id != "display.monitor" )
		{
			if ( !CircuitTvSize.Screen( id ) ) check.Near( normal.Position, go.WorldPosition, 0.001f, id + " unaffected origin" );
			return;
		}
		var size = box.Scale * go.WorldScale;
		check.Near( new Vector3( look.Size.y, look.Size.x, look.Size.z ) * expected, size, 0.002f, "physical TV dimensions" );
		var center = go.WorldPosition + go.WorldRotation * (box.Center * go.WorldScale);
		check.Near( surface.Position, center - surface.Rotation.Forward * (size.x * 0.5f), 0.002f, "TV back touches rotated surface" );
	}
}
